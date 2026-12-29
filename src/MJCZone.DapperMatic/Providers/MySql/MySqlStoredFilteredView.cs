using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// A view as MySQL or MariaDB stores it.
/// </summary>
/// <param name="name">The name.</param>
/// <param name="tableName">The table that the view was created for, or null when DapperMatic did not create it.</param>
/// <param name="view">The declaration the view was created from, or null when DapperMatic did not create it.</param>
/// <param name="isDefinerView">Whether the view reads the table with the permissions of the account that created it.</param>
/// <param name="columns">The columns, in order.</param>
internal sealed class MySqlStoredFilteredView(
    string name,
    string? tableName,
    DmMySqlFilteredView? view,
    bool isDefinerView,
    IReadOnlyList<string> columns
)
{
    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets the table that the view was created for, or null when DapperMatic did not create it.
    /// </summary>
    public string? TableName { get; } = tableName;

    /// <summary>
    /// Gets the declaration the view was created from, or null when DapperMatic did not create it.
    /// </summary>
    public DmMySqlFilteredView? View { get; } = view;

    /// <summary>
    /// Gets a value indicating whether the view reads the table with the permissions of the account that created it.
    /// </summary>
    public bool IsDefinerView { get; } = isDefinerView;

    /// <summary>
    /// Gets the columns, in order.
    /// </summary>
    public IReadOnlyList<string> Columns { get; } = columns;
}
