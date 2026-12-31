namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A view that was dropped, because the database does not change what it uses.
/// </summary>
public sealed class DmReleasedView
{
    /// <summary>
    /// Gets the schema of the view.
    /// </summary>
    public required string SchemaName { get; init; }

    /// <summary>
    /// Gets the name of the view.
    /// </summary>
    public required string ViewName { get; init; }

    /// <summary>
    /// Gets a value indicating whether this was a materialized view with rows.
    /// </summary>
    internal bool WasPopulated { get; init; }

    /// <summary>
    /// Gets the SQL statements that give the view back what its model does not have, such as permissions, each with the columns that
    /// the view must still have for it.
    /// </summary>
    internal IReadOnlyList<(string Sql, IReadOnlyList<string> Columns)> RestoreStatements { get; init; } = [];
}
