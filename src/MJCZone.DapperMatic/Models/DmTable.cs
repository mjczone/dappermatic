using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents a table in a database.
/// </summary>
[Serializable]
public class DmTable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmTable"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmTable() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmTable"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <param name="primaryKey">The primary key constraint of the table.</param>
    /// <param name="checkConstraints">The check constraints of the table.</param>
    /// <param name="defaultConstraints">The default constraints of the table.</param>
    /// <param name="uniqueConstraints">The unique constraints of the table.</param>
    /// <param name="foreignKeyConstraints">The foreign key constraints of the table.</param>
    /// <param name="indexes">The indexes of the table.</param>
    [SetsRequiredMembers]
    public DmTable(
        string? schemaName,
        string tableName,
        DmColumn[]? columns = null,
        DmPrimaryKeyConstraint? primaryKey = null,
        DmCheckConstraint[]? checkConstraints = null,
        DmDefaultConstraint[]? defaultConstraints = null,
        DmUniqueConstraint[]? uniqueConstraints = null,
        DmForeignKeyConstraint[]? foreignKeyConstraints = null,
        DmIndex[]? indexes = null
    )
    {
        SchemaName = schemaName;
        TableName = tableName;
        Columns = columns == null ? [] : [.. columns];
        PrimaryKeyConstraint = primaryKey;
        CheckConstraints = checkConstraints == null ? [] : [.. checkConstraints];
        DefaultConstraints = defaultConstraints == null ? [] : [.. defaultConstraints];
        UniqueConstraints = uniqueConstraints == null ? [] : [.. uniqueConstraints];
        ForeignKeyConstraints = foreignKeyConstraints == null ? [] : [.. foreignKeyConstraints];
        Indexes = indexes == null ? [] : [.. indexes];

        // set schemaName and tableName on child objects
        foreach (var col in Columns)
        {
            col.SchemaName = schemaName;
            col.TableName = tableName;
        }
        if (PrimaryKeyConstraint != null)
        {
            PrimaryKeyConstraint!.SchemaName = schemaName;
            PrimaryKeyConstraint!.TableName = tableName;
        }
        foreach (var cc in CheckConstraints)
        {
            cc.SchemaName = schemaName;
            cc.TableName = tableName;
        }
        foreach (var dc in DefaultConstraints)
        {
            dc.SchemaName = schemaName;
            dc.TableName = tableName;
        }
        foreach (var uc in UniqueConstraints)
        {
            uc.SchemaName = schemaName;
            uc.TableName = tableName;
        }
        foreach (var fk in ForeignKeyConstraints)
        {
            fk.SchemaName = schemaName;
            fk.TableName = tableName;
        }
        foreach (var ix in Indexes)
        {
            ix.SchemaName = schemaName;
            ix.TableName = tableName;
        }
    }

    /// <summary>
    /// Gets or sets the schema name of the table.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the name of the table.
    /// </summary>
    public required string TableName { get; set; }

    /// <summary>
    /// Gets or sets the text that the database keeps with the table. SQLite ignores it.
    /// </summary>
    /// <remarks>
    /// Null is no comment for a new table, and reconciliation does not compare it. An empty text removes the comment of an
    /// existing table.
    /// </remarks>
    public string? Comment { get; set; }

    /// <summary>
    /// Gets or sets the names this table has had before, most recent first.
    /// </summary>
    /// <remarks>
    /// Reconciliation renames an existing table found under one of these names instead of creating a new one.
    /// The names cost nothing to keep: they are only consulted when the current name is missing.
    /// </remarks>
    public List<string> PreviousNames { get; set; } = [];

    /// <summary>
    /// Gets or sets the names of columns the table no longer has. Reconciliation drops them when it applies drops.
    /// </summary>
    public List<string> DroppedColumns { get; set; } = [];

    /// <summary>
    /// Gets or sets the names of unique, check, default and foreign key constraints the table no longer has.
    /// Reconciliation drops them when it applies drops.
    /// </summary>
    public List<string> DroppedConstraints { get; set; } = [];

    /// <summary>
    /// Gets or sets the names of indexes the table no longer has. Reconciliation drops them when it applies drops.
    /// </summary>
    public List<string> DroppedIndexes { get; set; } = [];

    /// <summary>
    /// Gets or sets the columns of the table.
    /// </summary>
    public List<DmColumn> Columns { get; set; } = [];

    /// <summary>
    /// Gets or sets the primary key constraint of the table.
    /// </summary>
    public DmPrimaryKeyConstraint? PrimaryKeyConstraint { get; set; }

    /// <summary>
    /// Gets or sets the check constraints of the table.
    /// </summary>
    public List<DmCheckConstraint> CheckConstraints { get; set; } = [];

    /// <summary>
    /// Gets or sets the default constraints of the table.
    /// </summary>
    public List<DmDefaultConstraint> DefaultConstraints { get; set; } = [];

    /// <summary>
    /// Gets or sets the unique constraints of the table.
    /// </summary>
    public List<DmUniqueConstraint> UniqueConstraints { get; set; } = [];

    /// <summary>
    /// Gets or sets the foreign key constraints of the table.
    /// </summary>
    public List<DmForeignKeyConstraint> ForeignKeyConstraints { get; set; } = [];

    /// <summary>
    /// Gets or sets the indexes of the table.
    /// </summary>
    public List<DmIndex> Indexes { get; set; } = [];

    /// <summary>
    /// Gets or sets what the table has on one database only, such as PostgreSQL policies. The other databases ignore it.
    /// </summary>
    /// <remarks>JSON does not have them, because each kind is a class of its own.</remarks>
    [JsonIgnore]
    public List<DmProviderElement> ProviderElements { get; set; } = [];

    /// <summary>
    /// Returns a table that shares everything with this one except the provider elements that can be added afterwards.
    /// </summary>
    /// <returns>This table when it has no such elements, otherwise a copy.</returns>
    internal DmTable WithoutProviderElements()
    {
        if (ProviderElements.TrueForAll(e => e.IsPartOfTable))
        {
            return this;
        }

        var copy = (DmTable)MemberwiseClone();
        copy.ProviderElements = [.. ProviderElements.Where(e => e.IsPartOfTable)];
        return copy;
    }

    /// <summary>
    /// Returns a table that shares everything with this one except some indexes. Its columns do not ask for them either.
    /// </summary>
    /// <param name="indexes">The indexes to leave out.</param>
    /// <returns>This table when there are none, otherwise a copy.</returns>
    internal DmTable WithoutIndexes(IReadOnlyCollection<DmIndex> indexes)
    {
        ArgumentNullException.ThrowIfNull(indexes);
        if (indexes.Count == 0)
        {
            return this;
        }

        bool Has(IReadOnlyList<DmOrderedColumn> keys, DmColumn column) =>
            keys.Any(k => k.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase));

        var copy = WithIndexes([.. Indexes.Except(indexes)]);
        copy.Columns =
        [
            .. Columns.Select(column =>
            {
                if (!indexes.Any(i => Has(i.Columns, column)) || copy.Indexes.Exists(i => Has(i.Columns, column)))
                {
                    return column;
                }

                var own = column.Copy();
                own.IsIndexed = false;
                own.IsUnique &= UniqueConstraints.Exists(u => u.Columns.Count == 1 && Has(u.Columns, column));
                return own;
            }),
        ];
        return copy;
    }

    /// <summary>
    /// Copies the model with its columns, constraints and indexes, for code that sets their schema or table name.
    /// </summary>
    /// <remarks><see cref="DmTableFactory"/> shares its models with the whole process. A name set on one of their parts
    /// would also be used by a connection to another database at the same time.</remarks>
    /// <returns>The copy.</returns>
    internal DmTable Copy()
    {
        var copy = (DmTable)MemberwiseClone();
        copy.Columns = [.. Columns.Select(c => c.Copy())];
        copy.PrimaryKeyConstraint = (DmPrimaryKeyConstraint?)PrimaryKeyConstraint?.Copy();
        copy.CheckConstraints = [.. CheckConstraints.Select(c => (DmCheckConstraint)c.Copy())];
        copy.DefaultConstraints = [.. DefaultConstraints.Select(c => (DmDefaultConstraint)c.Copy())];
        copy.UniqueConstraints = [.. UniqueConstraints.Select(c => (DmUniqueConstraint)c.Copy())];
        copy.ForeignKeyConstraints = [.. ForeignKeyConstraints.Select(c => (DmForeignKeyConstraint)c.Copy())];
        copy.Indexes = [.. Indexes.Select(i => i.Copy())];
        return copy;
    }

    /// <summary>
    /// Returns a table that shares everything with this one except the indexes.
    /// </summary>
    /// <param name="indexes">The indexes of the copy.</param>
    /// <returns>The copy.</returns>
    internal DmTable WithIndexes(List<DmIndex> indexes)
    {
        var copy = (DmTable)MemberwiseClone();
        copy.Indexes = indexes;
        return copy;
    }

    /// <summary>
    /// Copies the model with other columns.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <returns>The copy.</returns>
    internal DmTable WithColumns(List<DmColumn> columns)
    {
        var copy = (DmTable)MemberwiseClone();
        copy.Columns = columns;
        return copy;
    }

    /// <summary>
    /// Gets the model with only the indexes that a database creates: those for that database, and those for every database
    /// that they do not take the place of.
    /// </summary>
    /// <param name="providerType">The database.</param>
    /// <returns>The model itself when all of its indexes are for every database; otherwise, a copy.</returns>
    internal DmTable ForProvider(DbProviderType providerType)
    {
        if (Indexes.TrueForAll(i => i.ProviderType is null))
        {
            return this;
        }

        var own = Indexes.FindAll(i => i.ProviderType == providerType);
        var names = own.Select(i => i.IndexName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var replaced = Indexes.FindAll(i => i.ProviderType is null && names.Contains(i.IndexName));
        var copy = WithIndexes(
            Indexes.FindAll(i =>
                i.ProviderType == providerType || (i.ProviderType is null && !names.Contains(i.IndexName))
            )
        );

        // An index on one column also marks the column, and with that mark the column would bring the replaced index along
        copy.Columns =
        [
            .. Columns.Select(column =>
            {
                bool IsOn(DmIndex index) =>
                    index.Columns.Count == 1
                    && index.Columns[0].ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase);

                if (!replaced.Exists(IsOn) || copy.Indexes.Exists(i => i.ProviderType is null && IsOn(i)))
                {
                    return column;
                }

                var unmarked = column.Copy();
                unmarked.IsIndexed = false;
                if (
                    replaced.Exists(i => i is { IsUnique: true, Condition: null } && IsOn(i))
                    && !UniqueConstraints.Exists(uc =>
                        uc.Columns.Count == 1
                        && uc.Columns[0].ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    unmarked.IsUnique = false;
                }

                return unmarked;
            }),
        ];
        return copy;
    }

    /// <summary>
    /// Gets the indexes that a database ignores, because they are only for another one.
    /// </summary>
    /// <param name="providerType">The database.</param>
    /// <returns>The indexes. One that the database has under the same name for every database is not among them.</returns>
    internal List<DmIndex> GetIndexesForOthers(DbProviderType providerType)
    {
        var created = ForProvider(providerType).Indexes;
        return Indexes.FindAll(i =>
            i.ProviderType is not null
            && i.ProviderType != providerType
            && !created.Exists(c => c.IndexName.Equals(i.IndexName, StringComparison.OrdinalIgnoreCase))
        );
    }
}
