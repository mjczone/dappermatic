namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a run did with a sequence, function or view that is declared as dropped, such as with
/// <see cref="DmMigrator.DropView(string)"/>.
/// </summary>
public sealed class DmObjectDropResult
{
    /// <summary>
    /// Gets its key in the ledger, such as <c>view:public.active_users</c>.
    /// </summary>
    public required string ObjectKey { get; init; }

    /// <summary>
    /// Gets a value indicating whether the run dropped it. False when it did not exist, or was blocked.
    /// </summary>
    public bool Dropped { get; init; }

    /// <summary>
    /// Gets why it could not be dropped, or null. The next run tries again.
    /// </summary>
    public string? Blocked { get; init; }

    /// <summary>
    /// Returns the key and what happened.
    /// </summary>
    /// <returns>The key and what happened.</returns>
    public override string ToString() =>
        $"{ObjectKey}: {(Blocked is not null ? $"blocked: {Blocked}" : Dropped ? "dropped" : "did not exist")}";
}
