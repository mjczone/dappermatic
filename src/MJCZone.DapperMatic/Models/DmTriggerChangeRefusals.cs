namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Adds the changes that would leave a trigger behind that no longer works. The database allows them, and then refuses every write
/// that fires the trigger.
/// </summary>
/// <param name="refusals">The changes that the database itself refuses.</param>
/// <param name="triggers">For each column, the triggers that use it.</param>
/// <param name="followRenames">Whether the database renames a column in the triggers too.</param>
internal sealed class DmTriggerChangeRefusals(
    DmChangeRefusals refusals,
    ILookup<string, string> triggers,
    bool followRenames
) : DmChangeRefusals
{
    /// <inheritdoc/>
    public override string? ForTableRename() => refusals.ForTableRename();

    /// <inheritdoc/>
    public override string? ForColumnRename(string columnName) =>
        refusals.ForColumnRename(columnName) ?? (followRenames ? null : ForTrigger(columnName));

    /// <inheritdoc/>
    public override string? ForColumnAlteration(string columnName, DmColumnAlteration alteration) =>
        refusals.ForColumnAlteration(columnName, alteration);

    /// <inheritdoc/>
    public override string? ForColumnDrop(string columnName, IReadOnlyCollection<string>? changedFirst = null) =>
        refusals.ForColumnDrop(columnName, changedFirst) ?? ForTrigger(columnName);

    /// <inheritdoc/>
    public override string? ForTableDrop() => refusals.ForTableDrop();

    /// <inheritdoc/>
    public override string? ForCollation(string columnName) => refusals.ForCollation(columnName);

    private string? ForTrigger(string columnName) =>
        triggers[columnName].FirstOrDefault() is { } trigger
            ? $"the trigger '{trigger}' uses the column, so every write that fires it would fail. Add the trigger to the model, "
                + "or declare it as dropped"
            : null;
}
