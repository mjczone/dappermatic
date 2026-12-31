namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Describes what a reconciliation actually did.
/// </summary>
public sealed class DmTableReconciliationResult
{
    /// <summary>
    /// Gets the schema name of the table, if the provider supports schemas.
    /// </summary>
    public string? SchemaName { get; init; }

    /// <summary>
    /// Gets the name of the table.
    /// </summary>
    public required string TableName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the table itself was created.
    /// </summary>
    /// <remarks>
    /// When this is <see langword="true"/>, <see cref="Applied"/> holds a single table entry: the table
    /// and everything the model describes were created by one statement.
    /// </remarks>
    public bool TableCreated { get; init; }

    /// <summary>
    /// Gets the elements that were created.
    /// </summary>
    public IReadOnlyList<DmSchemaAddition> Applied { get; init; } = [];

    /// <summary>
    /// Gets the existing columns that were altered. Empty unless the reconciliation was asked for safe
    /// alterations.
    /// </summary>
    public IReadOnlyList<DmColumnAlteration> Altered { get; init; } = [];

    /// <summary>
    /// Gets the elements that were renamed from an earlier name.
    /// </summary>
    public IReadOnlyList<DmSchemaRename> Renamed { get; init; } = [];

    /// <summary>
    /// Gets the elements that were dropped. Empty unless the reconciliation was asked to apply drops.
    /// </summary>
    public IReadOnlyList<DmSchemaDrop> Dropped { get; init; } = [];

    /// <summary>
    /// Gets the indexes that were replaced. Empty unless the reconciliation was asked to replace indexes.
    /// </summary>
    public IReadOnlyList<DmIndexReplacement> ReplacedIndexes { get; init; } = [];

    /// <summary>
    /// Gets the generated columns that got another expression. Empty unless the reconciliation was asked to update generated
    /// columns.
    /// </summary>
    public IReadOnlyList<DmGeneratedColumnUpdate> UpdatedGeneratedColumns { get; init; } = [];

    /// <summary>
    /// Gets the columns that got another collation. Empty unless the reconciliation was asked to update collations.
    /// </summary>
    public IReadOnlyList<DmCollationUpdate> UpdatedCollations { get; init; } = [];

    /// <summary>
    /// Gets the comments that changed. Empty unless the reconciliation was asked to update comments.
    /// </summary>
    public IReadOnlyList<DmCommentUpdate> UpdatedComments { get; init; } = [];

    /// <summary>
    /// Gets the indexes that this database has without a part that the model declares, each with a note that says which part.
    /// </summary>
    /// <remarks>
    /// MySQL, for example, does not support conditions on indexes. An index that is left out altogether, such as a unique
    /// index with a condition, is in <see cref="Blocked"/> as <see cref="DmSchemaAddition.Unsupported"/>.
    /// </remarks>
    public IReadOnlyList<DmSchemaAddition> ReducedIndexes { get; init; } = [];

    /// <summary>
    /// Gets the changes made to what only one database has, such as PostgreSQL policies, in the order they are made.
    /// </summary>
    public IReadOnlyList<DmProviderElementChange> ProviderElementChanges { get; init; } = [];

    /// <summary>
    /// Gets the elements of the model that this database ignores, because they are for another one.
    /// </summary>
    /// <remarks>PostgreSQL policies are listed here on the other databases, where nothing enforces them.</remarks>
    public IReadOnlyList<DmProviderElement> IgnoredProviderElements { get; init; } = [];

    /// <summary>
    /// Gets the indexes of the model that this database ignores, because they are only for another one.
    /// </summary>
    public IReadOnlyList<DmIndex> IgnoredIndexes { get; init; } = [];

    /// <summary>
    /// Gets the elements that could not be created, altered, renamed or dropped, each with the reason.
    /// </summary>
    /// <remarks>
    /// The reasons range from a column the element depends on not being added in this call, which reconciling
    /// again with <see cref="DmReconcileElements.Columns"/> clears, to the database not supporting or refusing
    /// the change.
    /// </remarks>
    public IReadOnlyList<DmSchemaAddition> Blocked { get; init; } = [];

    /// <summary>
    /// Gets the drift detected while reconciling.
    /// </summary>
    /// <remarks>
    /// These differences were reported but deliberately not resolved, because resolving them could lose data or
    /// was not asked for.
    /// </remarks>
    public IReadOnlyList<DmSchemaDrift> Drift { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether anything was created, altered, renamed, replaced or dropped.
    /// </summary>
    public bool Changed =>
        Applied.Count > 0
        || Altered.Count > 0
        || Renamed.Count > 0
        || Dropped.Count > 0
        || ReplacedIndexes.Count > 0
        || UpdatedGeneratedColumns.Count > 0
        || UpdatedCollations.Count > 0
        || UpdatedComments.Count > 0
        || ProviderElementChanges.Count > 0;

    /// <summary>
    /// Gets a value indicating whether any drift was detected between the model and the database.
    /// </summary>
    public bool HasDrift => Drift.Count > 0;

    /// <summary>
    /// Gets the provider elements dropped to change a column they use, which are still to be created again.
    /// </summary>
    internal IReadOnlyList<DmProviderElementChange> ReleasedProviderElements { get; init; } = [];

    /// <summary>
    /// Gets the same for the elements of other tables.
    /// </summary>
    internal IReadOnlyList<(DmTable Table, DmProviderElementChange Change)> ReleasedElsewhere { get; init; } = [];

    /// <summary>
    /// Returns this result with what was done to the provider elements.
    /// </summary>
    /// <param name="elements">The changes that were made.</param>
    /// <param name="releasedByOthers">The elements of this table that were dropped to change a column of another table.</param>
    /// <param name="prepared">The changes that were made before the run.</param>
    /// <returns>The combined result.</returns>
    internal DmTableReconciliationResult With(
        DmProviderElementPlan elements,
        IEnumerable<DmProviderElementChange>? releasedByOthers = null,
        IEnumerable<DmProviderElementChange>? prepared = null
    )
    {
        List<DmProviderElementChange> released = [.. ReleasedProviderElements, .. releasedByOthers ?? []];
        return new()
        {
            SchemaName = SchemaName,
            TableName = TableName,
            TableCreated = TableCreated,
            Applied = Applied,
            Altered = Altered,
            Renamed = Renamed,
            Dropped = Dropped,
            ReplacedIndexes = ReplacedIndexes,
            UpdatedGeneratedColumns = UpdatedGeneratedColumns,
            UpdatedCollations = UpdatedCollations,
            UpdatedComments = UpdatedComments,
            ReducedIndexes = ReducedIndexes,
            IgnoredIndexes = IgnoredIndexes,
            Blocked = [.. Blocked, .. elements.Blocked],
            Drift = [.. Drift, .. elements.Drift],
            IgnoredProviderElements = elements.Ignored,

            // An element that was dropped for a column change and created again is not a new one
            ProviderElementChanges =
            [
                .. prepared ?? [],
                .. ProviderElementChanges,
                .. released.Where(r => !elements.Changes.Any(c => IsSameElement(r, c))),
                .. elements.Changes.Select(c =>
                    c.ChangeType == DmProviderElementChangeType.Created
                    && released.Any(r => IsSameElement(r, c))
                        ? new DmProviderElementChange(
                            c.ProviderType,
                            c.Kind,
                            c.Name,
                            DmProviderElementChangeType.Changed,
                            "created again, because a column it uses changed"
                        )
                        : c
                ),
            ],
        };
    }

    private static bool IsSameElement(DmProviderElementChange one, DmProviderElementChange other) =>
        one.Kind == other.Kind && one.Name.Equals(other.Name, StringComparison.OrdinalIgnoreCase);
}
