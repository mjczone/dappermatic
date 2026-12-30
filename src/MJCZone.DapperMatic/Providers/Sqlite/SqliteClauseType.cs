namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// What a clause in a SQLite table definition is.
/// </summary>
internal enum SqliteClauseType
{
    /// <summary>
    /// A clause that DapperMatic does not know. It is kept as it is.
    /// </summary>
    Other,

    /// <summary>
    /// A PRIMARY KEY clause.
    /// </summary>
    PrimaryKey,

    /// <summary>
    /// A NOT NULL clause.
    /// </summary>
    NotNull,

    /// <summary>
    /// A NULL clause.
    /// </summary>
    Null,

    /// <summary>
    /// A UNIQUE clause.
    /// </summary>
    Unique,

    /// <summary>
    /// A CHECK clause.
    /// </summary>
    Check,

    /// <summary>
    /// A DEFAULT clause.
    /// </summary>
    Default,

    /// <summary>
    /// A REFERENCES or FOREIGN KEY clause.
    /// </summary>
    ForeignKey,

    /// <summary>
    /// A GENERATED ALWAYS AS clause.
    /// </summary>
    Generated,

    /// <summary>
    /// A COLLATE clause.
    /// </summary>
    Collate,
}
