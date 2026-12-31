using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesEnumExistAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetEnumAsync(db, schemaName, enumName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetEnumNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? enumNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetEnumsAsync(db, schemaName, enumNameFilter, tx, cancellationToken).ConfigureAwait(false)
            ).Select(e => e.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlEnum?> GetEnumAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(enumName);
        return FindByName(
            await GetEnumsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false),
            [enumName]
        );
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlEnum>> GetEnumsAsync(
        IDbConnection db,
        string? schemaName,
        string? enumNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await ReadEnumsAsync(db, SqlGetEnums(schemaName, enumNameFilter), tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateEnumIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlEnum enumeration,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(enumeration);
        return CreateTypeIfNotExistsAsync(
            db,
            own => DoesEnumExistAsync(db, enumeration.SchemaName, enumeration.Name, own, cancellationToken),
            _ => Task.FromResult(GetCreateStatements(enumeration.SchemaName, enumeration)),
            tx,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateEnumIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IEnumerable<string> labels,
        bool hasCasts = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateEnumIfNotExistsAsync(
            db,
            new DmPostgreSqlEnum(enumName, labels, schemaName, hasCasts),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual Task<bool> AlterEnumIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlEnum enumeration,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(enumeration);
        return InTransactionAsync(
            db,
            tx,
            async own =>
            {
                var stored = await FindEnumAsync(db, enumeration.SchemaName, enumeration, null, own, cancellationToken)
                    .ConfigureAwait(false);
                if (stored is null)
                {
                    return false;
                }

                var plan = new TypePlan(isAdditive: false, applyChanges: true);
                await PlanEnumAsync(db, enumeration.SchemaName, enumeration, plan, own, cancellationToken)
                    .ConfigureAwait(false);
                await plan.RequireNoDrift().ExecuteAsync(this, db, own, cancellationToken).ConfigureAwait(false);
                return true;
            },
            cancellationToken: cancellationToken
        );
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameEnumIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        string newEnumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newEnumName);
        RequireSupportedName("enum", newEnumName);
        if (
            await GetEnumAsync(db, schemaName, enumName, tx, cancellationToken).ConfigureAwait(false) is not { } stored
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(db, GetRenameStatements(stored, newEnumName), tx, cancellationToken)
            .ConfigureAwait(false);
        await ReloadTypesAsync(db, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropEnumIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetEnumAsync(db, schemaName, enumName, tx, cancellationToken).ConfigureAwait(false) is not { } stored
        )
        {
            return false;
        }

        var typeName = QualifyStoredName(stored.SchemaName!, stored.Name);
        await ExecuteTogetherAsync(
                db,
                [
                    .. stored.HasCasts ? [SqlDropEnumCast(typeName, "text")] : Array.Empty<string>(),
                    .. GetNumberCastDrops(typeName, stored, stored.NumberFunction),
                    SqlDropEnum(typeName),
                ],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    // CASE value WHEN 1 THEN 'Shipped'::text, as PostgreSQL writes it. A bigint or a negative number is in quotes.
    [GeneratedRegex(@"WHEN \(?'?(-?\d+)'?\)?(?:::\w+)? THEN '((?:[^']|'')*)'")]
    private static partial Regex NumberOfLabel();

    private async Task<List<DmPostgreSqlEnum>> ReadEnumsAsync(
        IDbConnection db,
        (string Sql, object Parameters) query,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var rows = await QueryAsync<(
            string schema_name,
            string enum_name,
            string? label,
            bool has_casts,
            string? number_type,
            string? number_function,
            string? number_function_body
        )>(db, query.Sql, query.Parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var enums = new List<DmPostgreSqlEnum>();
        foreach (var values in rows.GroupBy(r => (r.schema_name, r.enum_name)))
        {
            var first = values.First();
            var numbers = NumberOfLabel()
                .Matches(first.number_function_body ?? string.Empty)
                .ToDictionary(
                    m => m.Groups[2].Value.Replace("''", "'", StringComparison.Ordinal),
                    m => long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)
                );
            enums.Add(
                new DmPostgreSqlEnum(
                    first.enum_name,
                    values
                        .Select(v => v.label)
                        .OfType<string>()
                        .Select(l => new DmPostgreSqlEnumValue(l, numbers.TryGetValue(l, out var number) ? number : null)),
                    first.schema_name,
                    first.has_casts,
                    first.number_type
                )
                {
                    NumberFunction = first.number_function,
                }
            );
        }

        return enums;
    }

    private List<string> GetCreateStatements(string? schemaName, DmPostgreSqlEnum enumeration)
    {
        var typeName = GetSchemaQualifiedIdentifierName(schemaName, enumeration.Name);
        List<string> statements = [SqlCreateEnum(schemaName, enumeration)];
        if (enumeration.HasCasts)
        {
            statements.Add(SqlCreateEnumTextCast(typeName));
            statements.AddRange(
                GetNumberCastStatements(
                    schemaName,
                    enumeration,
                    typeName,
                    [.. enumeration.Values.Where(v => v.Number is not null).Select(v => (v.Label, v.Number!.Value))]
                )
            );
        }

        return statements;
    }

    private IEnumerable<string> GetNumberCastStatements(
        string? schemaName,
        DmPostgreSqlEnum enumeration,
        string typeName,
        List<(string Label, long Number)> numbers
    )
    {
        if (enumeration.NumberType is not { } numberType || numbers.Count == 0)
        {
            return [];
        }

        var function = GetSchemaQualifiedIdentifierName(schemaName, GetNumberFunctionName(enumeration.Name));
        return
        [
            SqlCreateEnumNumberFunction(function, typeName, numberType, numbers),
            SqlCreateEnumNumberCast(function, typeName, numberType),
        ];
    }

    // Names that are too long get a hash, or two that begin in the same way would have one function
    private string GetNumberFunctionName(string enumName)
    {
        const string suffix = "_from_number";
        var name = NormalizeName(enumName);
        if (name.Length + suffix.Length <= 63)
        {
            return name + suffix;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..8].ToLowerInvariant();
        var length = 63 - suffix.Length - hash.Length - 1;
        return $"{name[..length]}_{hash}{suffix}";
    }

    /// <summary>
    /// Gets the name that the number function has when its enum type gets another name, or null when it keeps its own.
    /// </summary>
    private string? GetRenamedNumberFunction(DmPostgreSqlEnum stored, string newEnumName) =>
        stored.NumberFunction == QualifyStoredName(stored.SchemaName!, GetNumberFunctionName(stored.Name))
            ? GetNumberFunctionName(newEnumName)
            : null;

    private List<string> GetRenameStatements(DmPostgreSqlEnum stored, string newEnumName)
    {
        List<string> statements = [SqlRenameType(QualifyStoredName(stored.SchemaName!, stored.Name), newEnumName)];
        if (GetRenamedNumberFunction(stored, newEnumName) is { } function)
        {
            // Another type can get the old name, and with it a function
            statements.Add(SqlRenameEnumNumberFunction(stored.NumberFunction!, stored.NumberType!, function));
        }

        return statements;
    }

    private IEnumerable<string> GetNumberCastDrops(string typeName, DmPostgreSqlEnum stored, string? numberFunction) =>
        stored.NumberType is { } numberType && numberFunction is not null
            ? [SqlDropEnumCast(typeName, numberType), SqlDropEnumNumberFunction(numberFunction, numberType)]
            : [];

    private async Task<DmPostgreSqlEnum?> FindEnumAsync(
        IDbConnection db,
        string? schemaName,
        DmPostgreSqlEnum declared,
        TypePlan? plan,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        FindByName(
            await GetEnumsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false),
            GetPossibleNames(schemaName, declared.Name, declared.PreviousNames, plan)
        );

    /// <summary>
    /// Compares a declared enum type with the database, and adds what follows to the plan.
    /// </summary>
    private async Task PlanEnumAsync(
        IDbConnection db,
        string? schemaName,
        DmPostgreSqlEnum declared,
        TypePlan plan,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var stored = await FindEnumAsync(db, schemaName, declared, plan, tx, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            plan.Add(declared, DmProviderElementChangeType.Created);
            plan.Statements.AddRange(GetCreateStatements(schemaName, declared));
            plan.NewNames.Add(GetStoredTypeName(schemaName, declared.Name));
            return;
        }

        var typeName = QualifyStoredName(stored.SchemaName!, stored.Name);
        var numberFunction = stored.NumberFunction;
        if (!IsNameOf(stored.Name, declared.Name))
        {
            if (plan.IsAdditive)
            {
                plan.PostponedNames.Add(declared.Name);
            }
            else
            {
                RequireSupportedName("enum", declared.Name);
                plan.Add(declared, DmProviderElementChangeType.Renamed, $"was '{stored.Name}'");
                plan.Statements.AddRange(GetRenameStatements(stored, declared.Name));
                typeName = QualifyStoredName(stored.SchemaName!, NormalizeName(declared.Name));
                plan.NewNames.Add(typeName);
                if (GetRenamedNumberFunction(stored, declared.Name) is { } renamed)
                {
                    numberFunction = QualifyStoredName(stored.SchemaName!, renamed);
                }
            }
        }

        var names = PlanEnumValues(typeName, declared, stored, plan);
        PlanEnumCasts(schemaName, typeName, numberFunction, declared, stored, names, plan);
    }

    /// <summary>
    /// Plans the values of an enum type.
    /// </summary>
    /// <returns>The label that each declared value has in the database once the plan is carried out.</returns>
    private Dictionary<string, string> PlanEnumValues(
        string typeName,
        DmPostgreSqlEnum declared,
        DmPostgreSqlEnum stored,
        TypePlan plan
    )
    {
        var labels = stored.Values.Select(v => v.Label).ToList();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var value in declared.Values)
        {
            // A previous name that another value has now is that value
            var label = value
                .PreviousNames.Where(p => declared.Values.All(v => v.Label != p))
                .Prepend(value.Label)
                .FirstOrDefault(labels.Contains);
            if (label is null)
            {
                continue;
            }

            if (label != value.Label && !plan.IsAdditive)
            {
                plan.Add(
                    declared,
                    "enum value",
                    $"{declared.Name}.{value.Label}",
                    DmProviderElementChangeType.Renamed,
                    $"was '{label}'"
                );
                plan.Statements.Add(SqlRenameEnumValue(typeName, label, value.Label));
                labels[labels.IndexOf(label)] = value.Label;
                label = value.Label;
            }

            names[value.Label] = label;
        }

        // Each new value goes after the one that is declared before it
        string? before = null;
        foreach (var value in declared.Values)
        {
            if (!names.ContainsKey(value.Label))
            {
                var neighbor = before ?? labels.FirstOrDefault();
                plan.Add(declared, "enum value", $"{declared.Name}.{value.Label}", DmProviderElementChangeType.Created);
                plan.Statements.Add(SqlAddEnumValue(typeName, value.Label, neighbor, isAfter: before is not null));
                labels.Insert(before is null ? 0 : labels.IndexOf(before) + 1, value.Label);
                names[value.Label] = value.Label;
            }

            before = names[value.Label];
        }

        foreach (var label in labels.Except(names.Values))
        {
            plan.AddDrift(
                $"{declared.Name}.{label}",
                "absent",
                "present",
                $"The enum '{declared.Name}' also has the value '{label}'. PostgreSQL cannot remove a value."
            );
        }

        var known = labels.Where(names.ContainsValue).ToList();
        if (!known.SequenceEqual(declared.Values.Select(v => names[v.Label])))
        {
            plan.AddDrift(
                declared.Name,
                string.Join(", ", declared.Values),
                string.Join(", ", known),
                $"The values of the enum '{declared.Name}' have another order. PostgreSQL sorts by it, and cannot change it."
            );
        }

        return names;
    }

    private void PlanEnumCasts(
        string? schemaName,
        string typeName,
        string? numberFunction,
        DmPostgreSqlEnum declared,
        DmPostgreSqlEnum stored,
        Dictionary<string, string> names,
        TypePlan plan
    )
    {
        const string kind = "casts of enum";
        if (!declared.HasCasts)
        {
            if (stored.HasCasts && plan.ApplyChanges)
            {
                plan.Add(declared, kind, declared.Name, DmProviderElementChangeType.Dropped);
                plan.Statements.Add(SqlDropEnumCast(typeName, "text"));
                plan.Statements.AddRange(GetNumberCastDrops(typeName, stored, numberFunction));
            }
            else if (stored.HasCasts)
            {
                plan.AddDrift(declared.Name, "absent", "present", $"The enum '{declared.Name}' has casts, which the model does not want.");
            }

            return;
        }

        if (!stored.HasCasts)
        {
            plan.Add(declared, kind, declared.Name, DmProviderElementChangeType.Created, "from text");
            plan.Statements.Add(SqlCreateEnumTextCast(typeName));
        }

        var numbers = declared
            .Values.Where(v => v.Number is not null)
            .Select(v => (Label: names[v.Label], Number: v.Number!.Value))
            .ToList();
        if (stored.NumberType is null)
        {
            if (declared.NumberType is null || numbers.Count == 0)
            {
                return;
            }

            plan.Add(declared, kind, declared.Name, DmProviderElementChangeType.Created, "from numbers");
            plan.Statements.AddRange(GetNumberCastStatements(schemaName, declared, typeName, numbers));
            return;
        }

        // A declaration without numbers says nothing about them, but the function has the old label of a value that is renamed
        var numberType = declared.NumberType ?? stored.NumberType;
        var renamed = declared
            .Values.SelectMany(v => v.PreviousNames.Select(p => (Old: p, New: names[v.Label])))
            .GroupBy(r => r.Old, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().New, StringComparer.Ordinal);
        var current = stored
            .Values.Where(v => v.Number is not null)
            .Select(v => (Label: names.ContainsValue(v.Label) ? v.Label : renamed.GetValueOrDefault(v.Label, v.Label), Number: v.Number!.Value))
            .ToList();
        var isRenamed = stored.Values.Any(v => v.Number is not null && !names.ContainsValue(v.Label) && renamed.ContainsKey(v.Label));
        var isSameType = stored.NumberType == numberType;

        // A value that is no longer declared keeps its number, unless that is another value's now
        var kept = current.Where(c => !numbers.Exists(n => n.Label == c.Label || n.Number == c.Number)).ToList();
        var isAddition = current.TrueForAll(c => numbers.Contains(c) || kept.Contains(c));
        if (isSameType && !isRenamed && isAddition && numbers.TrueForAll(current.Contains))
        {
            return;
        }

        if (isSameType && isAddition)
        {
            // Along with a new or renamed value, or repaired
            plan.Statements.Add(
                SqlCreateEnumNumberFunction(numberFunction!, typeName, numberType, numbers.Concat(kept))
            );
        }
        else if (plan.ApplyChanges)
        {
            plan.Add(declared, kind, declared.Name, DmProviderElementChangeType.Changed, "other numbers");
            if (isSameType)
            {
                plan.Statements.Add(
                    SqlCreateEnumNumberFunction(numberFunction!, typeName, numberType, numbers.Concat(kept))
                );
            }
            else
            {
                plan.Statements.AddRange(GetNumberCastDrops(typeName, stored, numberFunction));
                plan.Statements.AddRange(
                    GetNumberCastStatements(schemaName, declared, typeName, [.. numbers, .. kept])
                );
            }
        }
        else
        {
            plan.AddDrift(
                declared.Name,
                string.Join(", ", numbers),
                string.Join(", ", current),
                $"The numbers that are cast to the enum '{declared.Name}' differ."
            );
        }
    }
}
