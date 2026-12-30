using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// The changes to a table that SQL Server is known to refuse.
/// </summary>
/// <remarks>
/// Probed against SQL Server 2017, 2019 and 2022: changing a decimal's precision is refused while an index or
/// statistics created by hand cover the column, and allowing nulls is accepted on indexed and foreign key columns alike.
/// Resizing a primary or foreign key column is refused here because SQL Server's documentation lists those columns among
/// the ones ALTER COLUMN refuses; that case has not been probed.
/// </remarks>
internal sealed class SqlServerChangeRefusals : DmChangeRefusals
{
    private readonly ILookup<string, string> _dependentsByColumn;
    private readonly string[] _dependentsOnTable;
    private readonly string[] _dependentsOnDrop;
    private readonly HashSet<string> _filteredIndexes;
    private readonly HashSet<string> _withStatistics;
    private readonly HashSet<string> _generated;
    private readonly HashSet<string> _inKey;
    private readonly HashSet<string> _referenced;
    private readonly HashSet<string> _inIndex;
    private readonly Dictionary<string, string> _types;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlServerChangeRefusals"/> class.
    /// </summary>
    /// <param name="table">The table as it exists in the database. Read here only: the caller may rename its parts later.</param>
    /// <param name="dependents">The objects bound to the table, the column each is bound to, or null for the table itself, 1 for a
    /// part of the table, such as a computed column or an index, and the object ID.</param>
    /// <param name="dependentsOnDrop">Those that are still there when the table is dropped.</param>
    /// <param name="columnsWithStatistics">The columns with statistics created by hand.</param>
    /// <param name="referencedColumns">The columns that a foreign key references, also one of another table.</param>
    public SqlServerChangeRefusals(
        DmTable table,
        IReadOnlyList<(string? ColumnName, string Dependent, int IsPartOfTable, int DependentId)> dependents,
        IReadOnlyList<(string? ColumnName, string Dependent, int IsPartOfTable, int DependentId)> dependentsOnDrop,
        IEnumerable<string> columnsWithStatistics,
        IEnumerable<string> referencedColumns
    )
    {
        var names = StringComparer.OrdinalIgnoreCase;
        _dependentsByColumn = dependents
            .Where(d => d.ColumnName is not null)
            .ToLookup(d => d.ColumnName!, d => d.Dependent, names);

        // The table's own parts do not stop it from being renamed.
        _dependentsOnTable = [.. dependents.Where(d => d.IsPartOfTable == 0).Select(d => d.Dependent).Distinct()];
        _dependentsOnDrop = [.. dependentsOnDrop.Where(d => d.IsPartOfTable == 0).Select(d => d.Dependent).Distinct()];
        _filteredIndexes = table.Indexes.Select(ix => $"filtered index {ix.IndexName}").ToHashSet(names);
        _withStatistics = columnsWithStatistics.ToHashSet(names);
        _referenced = referencedColumns.ToHashSet(names);
        _generated = table.Columns.Where(c => c.GeneratedExpression is not null).Select(c => c.ColumnName).ToHashSet(names);
        _inKey = (table.PrimaryKeyConstraint?.Columns ?? [])
            .Concat(table.ForeignKeyConstraints.SelectMany(fk => fk.SourceColumns))
            .Select(c => c.ColumnName)
            .ToHashSet(names);
        // A clustered columnstore index has every column
        var hasEveryColumn = table.Indexes.Exists(ix => ix is DmSqlServerIndex { IsClustered: true, IsColumnstore: true });
        _inIndex = table
            .Indexes.SelectMany(ix => ix.Columns)
            .Concat(table.UniqueConstraints.SelectMany(uc => uc.Columns))
            .Select(c => c.ColumnName)
            .Concat(table.Indexes.SelectMany(ix => ix.IncludedColumns))
            .Concat(hasEveryColumn ? table.Columns.Select(c => c.ColumnName) : [])
            .ToHashSet(names);
        _types = table.Columns.ToDictionary(
            c => c.ColumnName,
            c => c.GetProviderDataType(DbProviderType.SqlServer) ?? string.Empty,
            names
        );
    }

    /// <inheritdoc/>
    public override string? ForTableRename() => Reason("table", _dependentsOnTable);

    /// <inheritdoc/>
    public override string? ForColumnRename(string columnName) =>
        _generated.Contains(columnName)
            ? "SQL Server cannot rename a generated column; declare the old name as dropped to add it under the new one"
            : Reason("column", [.. _dependentsByColumn[columnName]]);

    /// <inheritdoc/>
    public override string? ForColumnAlteration(string columnName, DmColumnAlteration alteration)
    {
        if (Reason("column", [.. _dependentsByColumn[columnName]]) is { } reason)
        {
            return reason;
        }

        var type = _types.GetValueOrDefault(columnName, string.Empty);
        if (alteration.SqlType.Equals(type, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (_inKey.Contains(columnName))
        {
            return "SQL Server cannot resize a column in a primary or foreign key";
        }

        var isDecimal =
            type.StartsWith("decimal(", StringComparison.OrdinalIgnoreCase)
            || type.StartsWith("numeric(", StringComparison.OrdinalIgnoreCase);
        if (isDecimal && _inIndex.Contains(columnName))
        {
            return "SQL Server cannot change the precision of a column an index covers";
        }

        if (isDecimal && _withStatistics.Contains(columnName))
        {
            return "SQL Server cannot change the precision of a column that has statistics created by hand";
        }

        if (alteration.SqlType.Contains("(max)", StringComparison.OrdinalIgnoreCase) && _inIndex.Contains(columnName))
        {
            return "SQL Server cannot index a column this long, and an index covers it";
        }

        return null;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The indexes that use the column are dropped with it. A generated column is also dropped to change its expression, and
    /// nobody has looked for the foreign keys of other tables then.
    /// </remarks>
    public override string? ForColumnDrop(string columnName, IReadOnlyCollection<string>? changedFirst = null) =>
        _generated.Contains(columnName) && _referenced.Contains(columnName)
            ? "SQL Server does not allow it for a column that a foreign key references"
        : Reason(
            "column",
            [
                .. _dependentsByColumn[columnName]
                    .Where(d => !_filteredIndexes.Contains(d))
                    .Where(d =>
                        changedFirst?.Any(c => d.Equals($"computed column {c}", StringComparison.OrdinalIgnoreCase)) != true
                    ),
            ]
        )
        ?? (
            _withStatistics.Contains(columnName)
                ? "SQL Server cannot drop a column that has statistics created by hand"
                : null
        );

    /// <inheritdoc/>
    /// <remarks>
    /// Indexes, unique constraints and checks are dropped and created again. A filtered index is one of them.
    /// </remarks>
    public override string? ForCollation(string columnName) =>
        _generated.Contains(columnName) ? "SQL Server takes the collation of a generated column from its expression"
        : _inKey.Contains(columnName) ? "SQL Server does not allow it for a column in a primary or foreign key"
        : _referenced.Contains(columnName) ? "SQL Server does not allow it for a column that a foreign key references"
        : _withStatistics.Contains(columnName) ? "SQL Server does not allow it while the column has statistics created by hand"
        : Reason("column", [.. _dependentsByColumn[columnName].Where(d => !_filteredIndexes.Contains(d))]);

    /// <inheritdoc/>
    public override string? ForTableDrop() => Reason("table", _dependentsOnDrop);

    private static string? Reason(string what, string[] dependents) =>
        dependents.Length == 0 ? null : $"SQL Server does not allow it while the {what} is used by {string.Join(", ", dependents)}";
}
