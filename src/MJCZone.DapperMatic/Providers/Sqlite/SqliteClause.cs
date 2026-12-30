using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// A constraint, or another clause of a column, in a SQLite table definition.
/// </summary>
/// <param name="type">What the clause is.</param>
/// <param name="start">Where it starts in the text of its item, with CONSTRAINT and its name.</param>
/// <param name="end">Where it ends, exclusive.</param>
/// <param name="nameToken">The name after CONSTRAINT, or null without one.</param>
internal sealed class SqliteClause(SqliteClauseType type, int start, int end, SqliteToken? nameToken)
{
    /// <summary>
    /// Gets what the clause is.
    /// </summary>
    public SqliteClauseType Type { get; } = type;

    /// <summary>
    /// Gets where the clause starts in the text of its item.
    /// </summary>
    public int Start { get; } = start;

    /// <summary>
    /// Gets where the clause ends, exclusive.
    /// </summary>
    public int End { get; } = end;

    /// <summary>
    /// Gets the name after CONSTRAINT, or null without one.
    /// </summary>
    public SqliteToken? NameToken { get; } = nameToken;

    /// <summary>
    /// Gets or sets the name of the constraint, or the one that DapperMatic gives a constraint without a name.
    /// </summary>
    public string? ConstraintName { get; set; } = nameToken?.Name;

    /// <summary>
    /// Gets the columns in the parentheses of a key.
    /// </summary>
    public DmOrderedColumn[] Columns { get; init; } = [];

    /// <summary>
    /// Gets the expression of a default, a check or a generated column.
    /// </summary>
    public string? Expression { get; init; }

    /// <summary>
    /// Gets a value indicating whether the primary key is descending.
    /// </summary>
    public bool IsDescending { get; init; }

    /// <summary>
    /// Gets a value indicating whether the primary key is AUTOINCREMENT.
    /// </summary>
    public bool IsAutoIncrement { get; init; }

    /// <summary>
    /// Gets a value indicating whether the values of a generated column are stored.
    /// </summary>
    public bool IsStored { get; init; }

    /// <summary>
    /// Gets the name of a collation.
    /// </summary>
    public string? Collation { get; init; }

    /// <summary>
    /// Gets the table that a foreign key references.
    /// </summary>
    public string? ReferencedTableName { get; init; }

    /// <summary>
    /// Gets the columns that a foreign key references.
    /// </summary>
    public DmOrderedColumn[] ReferencedColumns { get; init; } = [];

    /// <summary>
    /// Gets what a foreign key does when the referenced row is deleted.
    /// </summary>
    public DmForeignKeyAction? OnDelete { get; init; }

    /// <summary>
    /// Gets what a foreign key does when the referenced row is updated.
    /// </summary>
    public DmForeignKeyAction? OnUpdate { get; init; }
}
