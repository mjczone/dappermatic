using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public override async Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> PrepareProviderElementsAsync(
        IDbConnection db,
        IReadOnlyList<DmTable> tables,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(tables);
        List<DmTable> withTypes = [.. tables.Where(HasTypes)];
        if (withTypes.Count == 0)
        {
            return [];
        }

        RefuseContradictoryTypes(withTypes);
        var changes = new List<(DmTable Table, DmProviderElementChange Change)>();
        await InTransactionAsync(
                db,
                null,
                async tx =>
                {
                    foreach (var table in withTypes)
                    {
                        var plan = await ApplyTypesAsync(db, table, isAdditive: true, false, tx, cancellationToken)
                            .ConfigureAwait(false);
                        changes.AddRange(plan.Changes.Select(c => (table, c)));
                    }

                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        if (changes.Count > 0)
        {
            await ReloadTypesAsync(db, cancellationToken).ConfigureAwait(false);
        }

        return changes;
    }

    /// <inheritdoc/>
    public override async Task<DmProviderElementPlan> ApplyElementsBeforeTableAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!HasTypes(table))
        {
            return new DmProviderElementPlan();
        }

        RefuseContradictoryTypes([table]);
        var plan = await InTransactionAsync(
                db,
                tx,
                own => ApplyTypesAsync(db, table, isAdditive: false, applyChanges, own, cancellationToken),
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        if (plan.Changes.Count > 0)
        {
            await ReloadTypesAsync(db, cancellationToken).ConfigureAwait(false);
        }

        return new DmProviderElementPlan { Changes = plan.Changes };
    }

    /// <summary>
    /// Writes the type of a column with the schema of the table, when that schema has it. The table does not have to be in the
    /// search path.
    /// </summary>
    private async Task<DmColumn> WithTypeOfSchemaAsync(
        IDbConnection db,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var type = column.GetProviderDataType(ProviderType) ?? column.GetProviderDataType(DbProviderType.Other);
        if (
            type is null
            || await FindTypeOfSchemaAsync(db, column.SchemaName, type, tx, cancellationToken).ConfigureAwait(false)
                is not { } ownType
        )
        {
            return column;
        }

        var copy = column.Copy();
        copy.SetProviderDataType(ProviderType, ownType);
        return copy;
    }

    /// <summary>
    /// Finds a type that is written without a schema in a schema.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="type">The type, perhaps an array.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="plan">A plan that can create the type, or give it its name, or null.</param>
    /// <returns>The type with its schema, or null when it is a type of PostgreSQL itself, or the schema does not have it.</returns>
    private async Task<string?> FindTypeOfSchemaAsync(
        IDbConnection db,
        string? schemaName,
        string type,
        IDbTransaction? tx,
        CancellationToken cancellationToken,
        TypePlan? plan = null
    )
    {
        if (
            SimpleTypeName().Match(type) is not { Success: true } match
            || GetDataTypeRegistry().GetDataTypeByName(match.Groups[1].Value) is not null
        )
        {
            return null;
        }

        schemaName = NormalizeSchemaName(schemaName) ?? DefaultSchema;
        var typeName = match.Groups[1].Value is ['"', .., '"'] quoted
            ? quoted[1..^1]
            : match.Groups[1].Value.ToLowerInvariant();
        var qualifiedName = QualifyStoredName(schemaName, typeName);
        if (plan?.NewNames.Contains(qualifiedName) != true)
        {
            var (sql, parameters) = SqlDoesTypeExist(schemaName, typeName);
            if (
                !await ExecuteScalarAsync<bool>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false)
            )
            {
                return null;
            }
        }

        return qualifiedName + match.Groups[2].Value;
    }

    /// <summary>
    /// Adds the enum types, domains and extensions that the tables of a schema need to their models.
    /// </summary>
    private async Task ReadTypesAsync(
        IDbConnection db,
        string? schemaName,
        IReadOnlyList<DmTable> tables,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetTypesOfTables(schemaName);
        var rows = await QueryAsync<(string table_name, string kind, string schema_name, string name, int position)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        rows.RemoveAll(r => !tables.Any(t => t.TableName == r.table_name));
        var own = NormalizeSchemaName(schemaName) ?? DefaultSchema;
        string? SchemaOf(string name) => name.Equals(own, StringComparison.OrdinalIgnoreCase) ? null : name;

        var enums = new Dictionary<string, List<DmPostgreSqlEnum>>(StringComparer.Ordinal);
        foreach (var schema in rows.Where(r => r.kind == "enum").Select(r => r.schema_name).Distinct())
        {
            enums[schema] = await ReadEnumsAsync(db, SqlGetEnums(schema, isStoredName: true), tx, cancellationToken).ConfigureAwait(false);
        }

        var domains = new Dictionary<string, List<DmPostgreSqlDomain>>(StringComparer.Ordinal);
        foreach (var schema in rows.Where(r => r.kind == "domain").Select(r => r.schema_name).Distinct())
        {
            var (domainsSql, domainsParameters) = SqlGetDomains(schema, isStoredName: true);
            domains[schema] = await ReadDomainsAsync(db, domainsSql, domainsParameters, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var table in tables)
        {
            foreach (var row in rows.Where(r => r.table_name == table.TableName))
            {
                switch (row.kind)
                {
                    case "extension":
                        // The version is of the server, not of the model
                        var isDefault = row.schema_name.Equals(DefaultSchema, StringComparison.OrdinalIgnoreCase);
                        table.ProviderElements.Add(new DmPostgreSqlExtension(row.name, isDefault ? null : row.schema_name));
                        break;
                    case "enum":
                        var e = enums[row.schema_name].First(x => x.Name == row.name);
                        table.ProviderElements.Add(
                            new DmPostgreSqlEnum(e.Name, e.Values, SchemaOf(row.schema_name), e.HasCasts, e.NumberType)
                        );
                        break;
                    default:
                        var d = domains[row.schema_name].First(x => x.Name == row.name);
                        table.ProviderElements.Add(
                            new DmPostgreSqlDomain(
                                d.Name,
                                d.DataType,
                                d.Check,
                                SchemaOf(row.schema_name),
                                d.DefaultExpression,
                                d.IsNullable,
                                d.Collation
                            )
                        );
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Creates a type or an extension if it does not exist, one connection at a time.
    /// </summary>
    private async Task<bool> CreateTypeIfNotExistsAsync(
        IDbConnection db,
        Func<IDbTransaction?, Task<bool>> exists,
        Func<IDbTransaction?, Task<List<string>>> getStatements,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (await exists(tx).ConfigureAwait(false))
        {
            return false;
        }

        var isCreated = await InTransactionAsync(
                db,
                tx,
                async own =>
                {
                    await ExecuteAsync(db, SqlLockTypes(), tx: own, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    if (await exists(own).ConfigureAwait(false))
                    {
                        return false;
                    }

                    foreach (var sql in await getStatements(own).ConfigureAwait(false))
                    {
                        await ExecuteAsync(db, sql, tx: own, cancellationToken: cancellationToken).ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        if (isCreated)
        {
            await ReloadTypesAsync(db, cancellationToken).ConfigureAwait(false);
        }

        return isCreated;
    }

    private async Task<TypePlan> ApplyTypesAsync(
        IDbConnection db,
        DmTable table,
        bool isAdditive,
        bool applyChanges,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var plan = await PlanTypesAsync(db, table, isAdditive, applyChanges, tx, cancellationToken).ConfigureAwait(false);
        if (plan.Statements.Count == 0 && plan.Attempts.Count == 0)
        {
            return plan;
        }

        // Another connection may have made the changes while this one waited
        await ExecuteAsync(db, SqlLockTypes(), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        foreach (
            var schemaName in table
                .ProviderElements.Where(e => e is DmPostgreSqlEnum or DmPostgreSqlDomain or DmPostgreSqlExtension)
                .Select(e => GetTypeSchema(table, e))
                .OfType<string>()
                .Distinct()
        )
        {
            await CreateSchemaIfNotExistsAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false);
        }

        plan = await PlanTypesAsync(db, table, isAdditive, applyChanges, tx, cancellationToken).ConfigureAwait(false);
        await plan.ExecuteAsync(this, db, tx, cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>
    /// Compares the types and extensions that a model declares with the database.
    /// </summary>
    private async Task<TypePlan> PlanTypesAsync(
        IDbConnection db,
        DmTable table,
        bool isAdditive,
        bool applyChanges,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // An extension can have the type of a domain, and a domain can be based on an enum
        var plan = new TypePlan(isAdditive, applyChanges);
        plan.DeclaredNames.AddRange(
            table
                .ProviderElements.Where(e => e is DmPostgreSqlEnum or DmPostgreSqlDomain)
                .Select(e => GetSchemaQualifiedIdentifierName(GetTypeSchema(table, e), e.Name))
        );
        foreach (var extension in table.ProviderElements.OfType<DmPostgreSqlExtension>())
        {
            await PlanExtensionAsync(db, extension, plan, tx, cancellationToken).ConfigureAwait(false);
        }

        foreach (var enumeration in table.ProviderElements.OfType<DmPostgreSqlEnum>())
        {
            await PlanEnumAsync(db, GetTypeSchema(table, enumeration), enumeration, plan, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var domain in InOrderOfCreation([.. table.ProviderElements.OfType<DmPostgreSqlDomain>()]))
        {
            await PlanDomainAsync(db, GetTypeSchema(table, domain), domain, plan, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        return plan;
    }

    /// <summary>
    /// Puts each domain after the one that it is based on.
    /// </summary>
    private List<DmPostgreSqlDomain> InOrderOfCreation(List<DmPostgreSqlDomain> domains)
    {
        var ordered = new List<DmPostgreSqlDomain>();
        while (domains.Count > 0)
        {
            var next =
                domains.Find(d => !domains.Exists(o => !ReferenceEquals(o, d) && IsNameOf(GetSimpleTypeName(d.DataType), o.Name)))
                ?? domains[0];
            ordered.Add(next);
            domains.Remove(next);
        }

        return ordered;
    }

    /// <summary>
    /// Reports the columns that do not have the enum type or the domain that the model gives them. DapperMatic does not convert
    /// them, because that locks the table and can fail on its rows.
    /// </summary>
    private async Task ReportColumnTypesAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        List<DmSchemaDrift> drift,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var types = table
            .ProviderElements.Select(e =>
                e switch
                {
                    DmPostgreSqlEnum x => x.PreviousNames.Prepend(x.Name).ToList(),
                    DmPostgreSqlDomain x => x.PreviousNames.Prepend(x.Name).ToList(),
                    _ => null,
                }
            )
            .OfType<List<string>>()
            .ToList();
        var declared = new List<(DmColumn Column, List<string> Names)>();
        foreach (var column in table.Columns)
        {
            var type = column.GetProviderDataType(ProviderType) ?? column.GetProviderDataType(DbProviderType.Other);
            var name = type is null ? null : GetSimpleTypeName(type);
            if (name is not null && types.Find(t => IsNameOf(name, t[0])) is { } names)
            {
                declared.Add((column, names));
            }
        }

        if (declared.Count == 0)
        {
            return;
        }

        var (sql, parameters) = SqlGetColumnTypes(table.SchemaName, existingTableName);
        var stored = await QueryAsync<(string column_name, string type_name, string full_type_name)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        foreach (var (column, names) in declared)
        {
            var match = stored.Find(s => s.column_name.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase));
            if (match.type_name is not null && !names.Exists(n => IsNameOf(match.type_name, n)))
            {
                drift.Add(
                    Drift(
                        column.ColumnName,
                        names[0],
                        match.full_type_name,
                        $"Column '{column.ColumnName}' is {match.full_type_name}, and the model says {names[0]}. "
                            + "To convert it, use AlterColumnIfExistsAsync."
                    )
                );
            }
        }
    }

    /// <summary>
    /// Lets the connection read values of new types. Npgsql reads the types of a database only once.
    /// </summary>
    private static async Task ReloadTypesAsync(IDbConnection db, CancellationToken cancellationToken)
    {
        if (db.State != ConnectionState.Open)
        {
            // The methods open and close a connection that is not open
            db.Open();
            try
            {
                await ReloadTypesAsync(db, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                db.Close();
            }

            return;
        }

        // The library has no reference to Npgsql. A profiler can have wrapped the connection.
        const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        object? connection = db;
        for (var depth = 0; connection is not null && depth < 5; depth++)
        {
            var type = connection.GetType();
            if (type.GetMethod("ReloadTypesAsync", [typeof(CancellationToken)]) is { } withToken)
            {
                await ((Task)withToken.Invoke(connection, [cancellationToken])!).ConfigureAwait(false);
                return;
            }

            if (type.GetMethod("ReloadTypesAsync", Type.EmptyTypes) is { } withoutToken)
            {
                await ((Task)withoutToken.Invoke(connection, [])!).ConfigureAwait(false);
                return;
            }

            var current = connection;
            connection = type.GetFields(members)
                .Where(f => typeof(IDbConnection).IsAssignableFrom(f.FieldType))
                .Select(f => f.GetValue(current))
                .FirstOrDefault(v => v is not null && !ReferenceEquals(v, current));
        }
    }

    // app.mood[] is mood
    private static string GetSimpleTypeName(string type) =>
        type.Split('.')[^1].Replace("[]", string.Empty, StringComparison.Ordinal).Trim('"');

    private static bool HasTypes(DmTable table) =>
        table.ProviderElements.Exists(e => e is DmPostgreSqlEnum or DmPostgreSqlDomain or DmPostgreSqlExtension);

    private static string? GetTypeSchema(DmTable table, DmProviderElement element) =>
        element switch
        {
            DmPostgreSqlEnum x => x.SchemaName ?? table.SchemaName,
            DmPostgreSqlDomain x => x.SchemaName ?? table.SchemaName,
            DmPostgreSqlExtension x => x.SchemaName,
            _ => null,
        };

    /// <summary>
    /// Refuses two different declarations of one type, because each run would change it back.
    /// </summary>
    private void RefuseContradictoryTypes(IReadOnlyList<DmTable> tables)
    {
        var twice = tables
            .SelectMany(t =>
                t.ProviderElements.Where(e => e is DmPostgreSqlEnum or DmPostgreSqlDomain or DmPostgreSqlExtension)
                    .Select(e =>
                        (
                            Table: t.TableName,
                            Element: e,
                            Name: e is DmPostgreSqlExtension
                                ? e.Name.ToLowerInvariant()
                                : GetSchemaQualifiedIdentifierName(GetTypeSchema(t, e), e.Name),
                            Facets: string.Join("\n", e.GetFacets().Where(f => f.Key != "schema"))
                        )
                    )
            )
            .GroupBy(e => (e.Element is DmPostgreSqlExtension, e.Name))
            .FirstOrDefault(g => g.Select(e => (e.Element.Kind, e.Facets)).Distinct().Count() > 1);
        if (twice is not null)
        {
            throw new InvalidOperationException(
                $"The models declare {twice.First().Element} in different ways: "
                    + $"{string.Join(", ", twice.Select(e => $"'{e.Table}'").Distinct())}."
            );
        }
    }

    private string GetStoredTypeName(string? schemaName, string name) =>
        QualifyStoredName(NormalizeSchemaName(schemaName) ?? DefaultSchema, NormalizeName(name));

    private string QualifyStoredName(string schemaName, string name) =>
        $"{QuoteStoredName(schemaName)}.{QuoteStoredName(name)}";

    /// <summary>
    /// Gets the names that a type can have in the database. A previous name that another declared type has now is not one.
    /// </summary>
    private IEnumerable<string> GetPossibleNames(
        string? schemaName,
        string name,
        IReadOnlyList<string> previousNames,
        TypePlan? plan
    ) =>
        previousNames
            .Where(p => plan?.DeclaredNames.Contains(GetSchemaQualifiedIdentifierName(schemaName, p)) != true)
            .Prepend(name);

    private TElement? FindByName<TElement>(List<TElement> stored, IEnumerable<string> names)
        where TElement : DmProviderElement =>
        names
            .Select(n => n.Trim())
            .Select(n => stored.Find(e => e.Name == n) ?? stored.Find(e => IsNameOf(e.Name, n)))
            .FirstOrDefault(e => e is not null);

    // A type with its digits, such as varchar(80), timestamp(3) with time zone, app.mood or integer[]
    [GeneratedRegex("""^(?:\w+|"[^"]+")(?:\.(?:\w+|"[^"]+"))?(?: +\w+)*(?: ?\([\d, ]+\))?(?: +\w+)*(?:\[\])*$""")]
    private static partial Regex DomainType();

    // A name without a schema, perhaps in quotes, and perhaps an array
    [GeneratedRegex("""^\s*(\w+|"[^"]+")((?:\[\])*)\s*$""")]
    private static partial Regex SimpleTypeName();

    /// <summary>
    /// What has to change for types and extensions.
    /// </summary>
    /// <param name="isAdditive">Whether to plan only what is missing, and leave the rest for the migration itself.</param>
    /// <param name="applyChanges">Whether to change what differs.</param>
    private sealed class TypePlan(bool isAdditive, bool applyChanges)
    {
        /// <summary>
        /// Gets a value indicating whether to plan only what is missing.
        /// </summary>
        public bool IsAdditive { get; } = isAdditive;

        /// <summary>
        /// Gets a value indicating whether to change what differs.
        /// </summary>
        public bool ApplyChanges { get; } = applyChanges;

        /// <summary>
        /// Gets the names of all types that the model declares, with their schemas and in quotes.
        /// </summary>
        public List<string> DeclaredNames { get; } = [];

        /// <summary>
        /// Gets the names of the types that the plan creates or renames, with their schemas and in quotes.
        /// </summary>
        public HashSet<string> NewNames { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Gets the names that types get only in the migration itself. What is based on them has to wait for it.
        /// </summary>
        public List<string> PostponedNames { get; } = [];

        /// <summary>
        /// Gets the changes.
        /// </summary>
        public List<DmProviderElementChange> Changes { get; } = [];

        /// <summary>
        /// Gets the statements that make the changes.
        /// </summary>
        public List<string> Statements { get; } = [];

        /// <summary>
        /// Gets the changes that the rows can break. Each is made on its own, before the statements.
        /// </summary>
        public List<(DmProviderElementChange Change, List<string> Statements)> Attempts { get; } = [];

        /// <summary>
        /// Gets the changes that the database refused.
        /// </summary>
        public List<DmSchemaAddition> Blocked { get; } = [];

        /// <summary>
        /// Gets the differences that stay.
        /// </summary>
        public List<DmSchemaDrift> Drift { get; } = [];

        /// <summary>
        /// Adds a change of an element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="type">What happens to it.</param>
        /// <param name="description">Details, or null.</param>
        public void Add(DmProviderElement element, DmProviderElementChangeType type, string? description = null) =>
            Add(element, element.Kind, element.Name, type, description);

        /// <summary>
        /// Adds a change of a part of an element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="kind">The kind of element.</param>
        /// <param name="name">The name of the element.</param>
        /// <param name="type">What happens to it.</param>
        /// <param name="description">Details, or null.</param>
        public void Add(
            DmProviderElement element,
            string kind,
            string name,
            DmProviderElementChangeType type,
            string? description = null
        ) =>
            Changes.Add(
                new DmProviderElementChange(DbProviderType.PostgreSql, kind, name, type, description)
                {
                    SharedElement = element,
                }
            );

        /// <summary>
        /// Adds a difference that stays.
        /// </summary>
        /// <param name="name">The name of the element.</param>
        /// <param name="expected">What the model says.</param>
        /// <param name="actual">What the database has.</param>
        /// <param name="description">The difference, in words.</param>
        public void AddDrift(string name, string expected, string actual, string description) =>
            Drift.Add(new DmSchemaDrift(DmSchemaElementType.ProviderElement, name, expected, actual, description));

        /// <summary>
        /// Refuses a plan that would leave a difference.
        /// </summary>
        /// <returns>The plan.</returns>
        public TypePlan RequireNoDrift() =>
            Drift.Count == 0 ? this : throw new InvalidOperationException(Drift[0].Description);

        /// <summary>
        /// Makes the changes.
        /// </summary>
        /// <param name="methods">The PostgreSQL methods.</param>
        /// <param name="db">The database connection.</param>
        /// <param name="tx">The transaction.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="throwOnRefusal">Whether a change that the database refuses throws, or is only noted.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        public async Task ExecuteAsync(
            PostgreSqlMethods methods,
            IDbConnection db,
            IDbTransaction? tx,
            CancellationToken cancellationToken,
            bool throwOnRefusal = false
        )
        {
            async Task RunAsync(IEnumerable<string> statements)
            {
                foreach (var sql in statements)
                {
                    await methods
                        .ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            foreach (var (change, statements) in Attempts)
            {
                if (throwOnRefusal)
                {
                    await RunAsync(statements).ConfigureAwait(false);
                    continue;
                }

                var refusal = await methods
                    .TryChangeAsync(db, () => RunAsync(statements), tx, cancellationToken)
                    .ConfigureAwait(false);
                if (refusal is not null)
                {
                    Changes.Remove(change);
                    Blocked.Add(new DmSchemaAddition(DmSchemaElementType.ProviderElement, change.Name, refusal));
                }
            }

            await RunAsync(Statements).ConfigureAwait(false);
        }
    }
}
