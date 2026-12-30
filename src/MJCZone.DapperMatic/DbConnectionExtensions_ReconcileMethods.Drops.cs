using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region Reconciliation drops

    /// <summary>
    /// Refuses a model that declares an element as dropped and also describes it, or gives it as a previous name.
    /// </summary>
    /// <param name="table">The model.</param>
    /// <exception cref="InvalidOperationException">The model contradicts itself.</exception>
    internal static void RefuseContradictoryDrops(DmTable table)
    {
        void Refuse(string kind, List<string> dropped, IEnumerable<(string Name, List<string> PreviousNames)> elements)
        {
            if (dropped.Count == 0)
            {
                return;
            }

            if (dropped.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidOperationException($"The model for table '{table.TableName}' declares a dropped {kind} without a name.");
            }

            foreach (var (name, previousNames) in elements)
            {
                if (dropped.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"The model for table '{table.TableName}' declares the {kind} '{name}' as dropped, but still has it."
                    );
                }

                if (previousNames.FirstOrDefault(p => dropped.Contains(p, StringComparer.OrdinalIgnoreCase)) is { } previous)
                {
                    throw new InvalidOperationException(
                        $"The model for table '{table.TableName}' declares the {kind} '{previous}' as dropped, but it is also a "
                            + $"previous name of '{name}'. Rename it or drop it, not both."
                    );
                }
            }
        }

        Refuse("column", table.DroppedColumns, table.Columns.Select(c => (c.ColumnName, c.PreviousNames)));

        // Indexes and constraints together, since a database can report a unique constraint as an index too.
        Refuse(
            "index or constraint",
            [.. table.DroppedIndexes, .. table.DroppedConstraints],
            table
                .UniqueConstraints.Cast<DmConstraint>()
                .Concat(table.CheckConstraints)
                .Concat(table.DefaultConstraints)
                .Concat(table.ForeignKeyConstraints)
                .Concat(table.PrimaryKeyConstraint is { } key ? [key] : [])
                .Select(c => (c.ConstraintName, c.PreviousNames))
                .Concat(table.Indexes.Select(i => (i.IndexName, i.PreviousNames)))
        );
    }

    /// <summary>
    /// Finds the foreign keys that reference a table, except those of the table itself that are being dropped.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The table's schema.</param>
    /// <param name="table">The table, as it is once its own dropped foreign keys are gone.</param>
    /// <param name="tx">The transaction, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign keys.</returns>
    internal static async Task<List<ForeignKeyReference>> GetForeignKeysToAsync(
        IDbConnection db,
        string? schemaName,
        DmTable table,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        bool IsThis(DmTable t) => SameTable(db, t.SchemaName, t.TableName, table.SchemaName, table.TableName);

        var others = await Database(db)
            .GetReferencingTablesAsync(db, schemaName, table.TableName, tx, cancellationToken)
            .ConfigureAwait(false);
        return
        [
            .. others
                .Where(t => !IsThis(t))
                .Append(table)
                .SelectMany(t => t.ForeignKeyConstraints.Select(fk => (Table: t, ForeignKey: fk)))
                .Where(r => ReferencesTable(db, r.Table.SchemaName, r.ForeignKey, table.SchemaName, table.TableName))
                .Select(r => new ForeignKeyReference(
                    r.Table.SchemaName,
                    r.Table.TableName,
                    r.ForeignKey,
                    isInSameSchema: r.ForeignKey.ReferencedSchemaName is null
                )),
        ];
    }

    /// <summary>
    /// Finds the elements declared as dropped that the table still has, and takes them out of <paramref name="actual"/>,
    /// so that the rest of the plan is worked out as if they were gone.
    /// </summary>
    private static async Task<List<DmSchemaDrop>> ResolveDropsAsync(
        IDbConnection db,
        DmTable table,
        DmTable actual,
        bool applyDrops,
        bool updateGeneratedColumns,
        bool tableIsReachable,
        DmChangeRefusals refusals,
        List<DmSchemaDrift> drift,
        List<DmSchemaAddition> blocked,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        static bool In(List<string> names, string? name) => name is not null && names.Contains(name, StringComparer.OrdinalIgnoreCase);
        static bool Same(string? a, string? b) => string.Equals(a, b, NameComparison);

        // Still under a previous name that this plan does not change, the table cannot be reached by its own name.
        applyDrops &= tableIsReachable;

        // MySQL reports a unique constraint as an index too, so either declaration finds it, and it is dropped once.
        bool IsDeclared(string name) => In(table.DroppedConstraints, name) || In(table.DroppedIndexes, name);

        var foreignKeys = actual.ForeignKeyConstraints.Where(fk => In(table.DroppedConstraints, fk.ConstraintName)).ToList();
        var indexes = actual.Indexes.Where(ix => IsDeclared(ix.IndexName)).ToList();
        var uniques = actual.UniqueConstraints.Where(uc => IsDeclared(uc.ConstraintName)).ToList();
        bool IsUniqueConstraint(DmIndex index) => actual.UniqueConstraints.Concat(uniques).Any(uc => Same(uc.ConstraintName, index.IndexName));
        var checks = actual.CheckConstraints.Where(cc => In(table.DroppedConstraints, cc.ConstraintName)).ToList();
        var defaults = actual.DefaultConstraints.Where(dc => In(table.DroppedConstraints, dc.ConstraintName)).ToList();
        var columns = actual.Columns.Where(c => In(table.DroppedColumns, c.ColumnName)).ToList();
        var primaryKey = actual.PrimaryKeyConstraint;
        var primaryKeyDeclared = primaryKey is not null && In(table.DroppedConstraints, primaryKey.ConstraintName);

        List<DmSchemaDrop> declared =
        [
            .. foreignKeys.Select(x => new DmSchemaDrop(DmSchemaElementType.ForeignKeyConstraint, x.ConstraintName)),
            .. indexes.Where(x => !IsUniqueConstraint(x)).Select(x => new DmSchemaDrop(DmSchemaElementType.Index, x.IndexName)),
            .. uniques.Select(x => new DmSchemaDrop(DmSchemaElementType.UniqueConstraint, x.ConstraintName)),
            .. checks.Select(x => new DmSchemaDrop(DmSchemaElementType.CheckConstraint, x.ConstraintName)),
            .. defaults.Select(x => new DmSchemaDrop(DmSchemaElementType.DefaultConstraint, x.ConstraintName)),
        ];

        if (!applyDrops)
        {
            foreach (var drop in declared.Concat(columns.Select(c => new DmSchemaDrop(DmSchemaElementType.Column, c.ColumnName))))
            {
                drift.Add(
                    new DmSchemaDrift(
                        drop.ElementType,
                        drop.Name,
                        "absent",
                        "present",
                        $"{drop} is declared as dropped, and is dropped when reconciliation applies drops."
                    )
                );
            }

            actual.Columns.RemoveAll(columns.Contains);
            return [];
        }

        if (primaryKeyDeclared)
        {
            blocked.Add(
                new DmSchemaAddition(
                    DmSchemaElementType.PrimaryKeyConstraint,
                    primaryKey!.ConstraintName,
                    "reconciliation does not drop a primary key; use DropPrimaryKeyConstraintIfExistsAsync"
                )
            );
        }

        actual.ForeignKeyConstraints.RemoveAll(foreignKeys.Contains);
        actual.Indexes.RemoveAll(indexes.Contains);
        actual.UniqueConstraints.RemoveAll(uniques.Contains);
        actual.CheckConstraints.RemoveAll(checks.Contains);
        actual.DefaultConstraints.RemoveAll(defaults.Contains);

        // Foreign keys of other tables. They are checked here because a database may not refuse: SQLite does not while
        // foreign keys are off, as they are in a migration, and PostgreSQL drops them along with an index.
        var references =
            columns.Count > 0 || uniques.Count > 0 || indexes.Any(ix => ix.IsUnique)
                ? await GetForeignKeysToAsync(db, table.SchemaName, actual, tx, cancellationToken).ConfigureAwait(false)
                : [];

        var drops = new List<DmSchemaDrop>();
        foreach (var drop in declared)
        {
            var key =
                uniques.FirstOrDefault(uc => drop.ElementType == DmSchemaElementType.UniqueConstraint && Same(uc.ConstraintName, drop.Name))?.Columns
                ?? indexes.FirstOrDefault(ix => ix.IsUnique && drop.ElementType == DmSchemaElementType.Index && Same(ix.IndexName, drop.Name))?.Columns;
            var reference = key is null
                ? null
                : references.FirstOrDefault(r =>
                    r.ForeignKey.ReferencedColumns.Select(c => c.ColumnName)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase)
                        .SetEquals(key.Select(c => c.ColumnName))
                );

            if (reference is null)
            {
                drops.Add(drop);
            }
            else
            {
                blocked.Add(new DmSchemaAddition(drop.ElementType, drop.Name, $"it cannot be dropped: {reference} needs it"));
            }
        }

        // A generated column goes before the columns that it uses
        columns = [.. columns.Where(c => c.GeneratedExpression is not null).Reverse(), .. columns.Where(c => c.GeneratedExpression is null)];
        var dropped = new List<string>();
        foreach (var column in columns)
        {
            var name = column.ColumnName;
            bool Uses(IEnumerable<DmOrderedColumn> ordered) => ordered.Any(c => Same(c.ColumnName, name));

            var usingForeignKeys = actual.ForeignKeyConstraints.Where(fk => Uses(fk.SourceColumns)).ToList();
            var usingIndexes = actual.Indexes.Where(ix => ix.Uses(name) && !IsUniqueConstraint(ix)).ToList();
            var usingUniques = actual.UniqueConstraints.Where(uc => Uses(uc.Columns)).ToList();
            // SQLite does not say which column a check is on, so the expression decides. A check that also uses a column that
            // stays says something about that one too, so dropping it is left to the model.
            var usingChecks = actual
                .CheckConstraints.Where(cc =>
                    Same(cc.ColumnName, name) || SqlExpressionText.Mentions(cc.Expression, name)
                )
                .ToList();
            var sharedCheck = usingChecks.FirstOrDefault(cc =>
                actual.Columns.Any(c => !columns.Contains(c) && SqlExpressionText.Mentions(cc.Expression, c.ColumnName))
            );

            var generatedUsers = actual.Columns.FindAll(c =>
                c != column && SqlExpressionText.Mentions(c.GeneratedExpression, name)
            );
            bool IsUpdated(DmColumn user) =>
                updateGeneratedColumns
                && table
                    .Columns.Find(c => Same(c.ColumnName, user.ColumnName) || In(c.PreviousNames, user.ColumnName))
                    ?.GetGeneratedExpression(Database(db).ProviderType)
                    is { } expression
                && !SqlExpressionText.Mentions(expression, name);

            var reason =
                primaryKey is not null && Uses(primaryKey.Columns) ? "it is part of the primary key"
                : references.FirstOrDefault(r => Uses(r.ForeignKey.ReferencedColumns)) is { } reference ? $"{reference} references it"
                : sharedCheck is not null
                    ? $"the check constraint '{sharedCheck.ConstraintName}' uses it; declare that constraint as dropped too"
                : generatedUsers.Find(c => !IsUpdated(c)) is { } user ? $"the generated column '{user.ColumnName}' uses it"
                : refusals.ForColumnDrop(name, [.. dropped, .. generatedUsers.Select(c => c.ColumnName)]);

            actual.Columns.Remove(column);
            if (reason is not null)
            {
                blocked.Add(new DmSchemaAddition(DmSchemaElementType.Column, name, $"it cannot be dropped: {reason}"));
                continue;
            }

            actual.ForeignKeyConstraints.RemoveAll(usingForeignKeys.Contains);
            actual.Indexes.RemoveAll(ix => ix.Uses(name));
            actual.UniqueConstraints.RemoveAll(usingUniques.Contains);
            actual.CheckConstraints.RemoveAll(usingChecks.Contains);
            actual.DefaultConstraints.RemoveAll(dc => Same(dc.ColumnName, name));

            drops.AddRange(usingForeignKeys.Select(x => new DmSchemaDrop(DmSchemaElementType.ForeignKeyConstraint, x.ConstraintName, name)));
            drops.AddRange(usingIndexes.Select(x => new DmSchemaDrop(DmSchemaElementType.Index, x.IndexName, name)));
            drops.AddRange(usingUniques.Select(x => new DmSchemaDrop(DmSchemaElementType.UniqueConstraint, x.ConstraintName, name)));
            drops.AddRange(usingChecks.Select(x => new DmSchemaDrop(DmSchemaElementType.CheckConstraint, x.ConstraintName, name)));
            drops.Add(new DmSchemaDrop(DmSchemaElementType.Column, name));
            dropped.Add(name);
        }

        return drops;
    }

    /// <summary>
    /// Makes the planned drops. In a transaction, a column is dropped together with what uses it, or not at all. Without
    /// one, as on MySQL, what was dropped before a refusal stays dropped, and is reported so.
    /// </summary>
    private static async Task<(List<DmSchemaDrop> Dropped, List<DmSchemaAddition> Refused)> DropAsync(
        IDbConnection db,
        DmTable table,
        IReadOnlyList<DmSchemaDrop> drops,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var dropped = new List<DmSchemaDrop>();
        var refused = new List<DmSchemaAddition>();

        foreach (var drop in drops.Where(d => d.UsedColumn is null))
        {
            List<DmSchemaDrop> together =
            [
                .. drops.Where(d => drop.ElementType == DmSchemaElementType.Column && drop.Name.Equals(d.UsedColumn, NameComparison)),
                drop,
            ];

            var done = new List<DmSchemaDrop>();
            var refusal = await Database(db)
                .TryChangeAsync(
                    db,
                    async () =>
                    {
                        foreach (var item in together)
                        {
                            if (await DropElementAsync(db, table, item, tx, cancellationToken).ConfigureAwait(false))
                            {
                                done.Add(item);
                            }
                        }
                    },
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);

            if (refusal is null || tx is null)
            {
                dropped.AddRange(done);
            }

            if (refusal is not null)
            {
                refused.Add(new DmSchemaAddition(drop.ElementType, drop.Name, $"dropping it was refused by the database: {refusal}"));
            }
        }

        return (dropped, refused);
    }

    private static Task<bool> DropElementAsync(
        IDbConnection db,
        DmTable table,
        DmSchemaDrop drop,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (schema, name) = (table.SchemaName, table.TableName);
        return drop.ElementType switch
        {
            DmSchemaElementType.ForeignKeyConstraint => db.DropForeignKeyConstraintIfExistsAsync(schema, name, drop.Name, tx, cancellationToken),
            DmSchemaElementType.Index => Database(db).DropOnlyIndexIfExistsAsync(db, schema, name, drop.Name, tx, cancellationToken),
            DmSchemaElementType.UniqueConstraint => db.DropUniqueConstraintIfExistsAsync(schema, name, drop.Name, tx, cancellationToken),
            DmSchemaElementType.CheckConstraint => db.DropCheckConstraintIfExistsAsync(schema, name, drop.Name, tx, cancellationToken),
            DmSchemaElementType.DefaultConstraint => db.DropDefaultConstraintIfExistsAsync(schema, name, drop.Name, tx, cancellationToken),
            DmSchemaElementType.Column => db.DropColumnIfExistsAsync(schema, name, drop.Name, tx, cancellationToken),
            _ => throw new NotSupportedException($"{drop.ElementType} cannot be dropped by reconciliation."),
        };
    }

    /// <summary>
    /// Determines whether two names are the same table, a schema that is not stated being the default one.
    /// </summary>
    private static bool SameTable(IDbConnection db, string? schemaName, string tableName, string? otherSchemaName, string otherTableName) =>
        db.GetSchemaQualifiedTableName(schemaName, tableName)
            .Equals(db.GetSchemaQualifiedTableName(otherSchemaName, otherTableName), NameComparison);

    /// <summary>
    /// Determines whether a foreign key, as read from the database, references a table.
    /// </summary>
    /// <remarks>
    /// Where there are no schemas, one read from the database is another database's, whose table is this one only if it is asked for by
    /// that name.
    /// </remarks>
    private static bool ReferencesTable(
        IDbConnection db,
        string? foreignKeySchemaName,
        DmForeignKeyConstraint foreignKey,
        string? schemaName,
        string tableName
    ) =>
        (
            foreignKey.ReferencedSchemaName is null
            || db.SupportsSchemas()
            || foreignKey.ReferencedSchemaName.Equals(schemaName, NameComparison)
        )
        && SameTable(db, foreignKey.ReferencedSchemaName ?? foreignKeySchemaName, foreignKey.ReferencedTableName, schemaName, tableName);

    /// <summary>
    /// A foreign key and the table it is on.
    /// </summary>
    internal sealed class ForeignKeyReference(
        string? schemaName,
        string tableName,
        DmForeignKeyConstraint foreignKey,
        bool isInSameSchema
    )
    {
        /// <summary>
        /// Gets the schema of the table the foreign key is on.
        /// </summary>
        public string? SchemaName { get; } = schemaName;

        /// <summary>
        /// Gets the table the foreign key is on.
        /// </summary>
        public string TableName { get; } = tableName;

        /// <summary>
        /// Gets the foreign key.
        /// </summary>
        public DmForeignKeyConstraint ForeignKey { get; } = foreignKey;

        /// <inheritdoc/>
        public override string ToString() => $"the foreign key '{ForeignKey.ConstraintName}' of table '{(isInSameSchema ? TableName : $"{SchemaName}.{TableName}")}'";
    }

    #endregion // Reconciliation drops
}
