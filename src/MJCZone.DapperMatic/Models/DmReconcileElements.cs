namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Selects which schema elements a reconciliation considers.
/// </summary>
/// <remarks>
/// These flags narrow which kinds of missing element are created. They never enable a destructive operation. Whether
/// existing columns may be altered, and whether elements the model declares as dropped are dropped, are separate choices,
/// made with the <c>applySafeAlterations</c> and <c>applyDrops</c> parameters of reconciliation.
/// </remarks>
[Flags]
public enum DmReconcileElements
{
    /// <summary>
    /// No elements. A plan computed with this value reports drift only.
    /// </summary>
    None = 0,

    /// <summary>
    /// Missing columns, and the types that they need, such as PostgreSQL enums.
    /// </summary>
    Columns = 1 << 0,

    /// <summary>
    /// A missing primary key constraint. Only applied when the table has no primary key at all;
    /// an existing primary key is never replaced.
    /// </summary>
    PrimaryKey = 1 << 1,

    /// <summary>
    /// Missing unique constraints.
    /// </summary>
    UniqueConstraints = 1 << 2,

    /// <summary>
    /// Missing check constraints.
    /// </summary>
    CheckConstraints = 1 << 3,

    /// <summary>
    /// Missing default constraints.
    /// </summary>
    DefaultConstraints = 1 << 4,

    /// <summary>
    /// Missing indexes.
    /// </summary>
    Indexes = 1 << 5,

    /// <summary>
    /// Missing foreign key constraints. Applied last, after every other element, so that columns
    /// added in the same call are available to reference.
    /// </summary>
    ForeignKeyConstraints = 1 << 6,

    /// <summary>
    /// What only one database has, such as PostgreSQL policies. Applied after the foreign keys.
    /// </summary>
    ProviderElements = 1 << 7,

    /// <summary>
    /// Every element kind.
    /// </summary>
    All = Columns
        | PrimaryKey
        | UniqueConstraints
        | CheckConstraints
        | DefaultConstraints
        | Indexes
        | ForeignKeyConstraints
        | ProviderElements,
}
