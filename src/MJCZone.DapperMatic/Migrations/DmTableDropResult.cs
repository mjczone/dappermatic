namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a run did with a table declared as dropped with <see cref="DmMigrator.DropTable(string)"/>.
/// </summary>
public sealed class DmTableDropResult
{
    /// <summary>
    /// Gets the table's key in the ledger: its schema-qualified name, with the schema resolved, in lowercase.
    /// </summary>
    public required string TableKey { get; init; }

    /// <summary>
    /// Gets a value indicating whether the run dropped the table. False when it did not exist, or was blocked.
    /// </summary>
    public bool Dropped { get; init; }

    /// <summary>
    /// Gets why the table could not be dropped, or null. The next run tries again.
    /// </summary>
    public string? Blocked { get; init; }

    /// <summary>
    /// Returns the table key and what happened.
    /// </summary>
    /// <returns>The table key and what happened.</returns>
    public override string ToString() =>
        $"{TableKey}: {(Blocked is not null ? $"blocked: {Blocked}" : Dropped ? "dropped" : "did not exist")}";
}
