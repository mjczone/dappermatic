using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// The changes that MySQL refuses because of the generated columns of a table.
/// </summary>
internal sealed class MySqlChangeRefusals(DmTable table) : DmChangeRefusals
{
    /// <inheritdoc/>
    public override string? ForColumnRename(string columnName) =>
        table.Columns.Find(c => SqlExpressionText.Mentions(c.GeneratedExpression, columnName)) is { } user
            ? $"MySQL does not allow it while the column is used by generated column {user.ColumnName}"
            : null;
}
