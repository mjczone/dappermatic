namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// Configures a <see cref="DmMigrator"/>.
/// </summary>
public sealed class DmMigrationOptions
{
    /// <summary>
    /// Gets or sets the schema the ledger table lives in. Null means the provider's default schema, resolved when
    /// the migrator runs. Ignored by providers without schemas.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the name of the ledger table that records each table's model fingerprint.
    /// </summary>
    public string TableStateTableName { get; set; } = "dm_table_state";

    /// <summary>
    /// Gets or sets a value indicating whether the ledger table is created when it does not exist. When false, a
    /// missing ledger is an error.
    /// </summary>
    public bool CreateLedgerIfMissing { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether instances running the migrator at the same time take turns. Leave it
    /// on unless only ever one instance migrates.
    /// </summary>
    public bool UseLock { get; set; } = true;

    /// <summary>
    /// Gets or sets the name the lock is derived from. Null derives it from the database and the ledger table, so
    /// applications with different ledgers never wait for each other.
    /// </summary>
    public string? LockName { get; set; }

    /// <summary>
    /// Gets or sets how long to wait for another instance to finish migrating before giving up with a
    /// <see cref="TimeoutException"/>.
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets how many times a run the database chose as the victim of a deadlock is run again, after a short
    /// pause. Zero throws the first deadlock.
    /// </summary>
    /// <remarks>
    /// Runs in different schemas hold no lock in common, so on SQL Server two of them changing tables at the same
    /// time, as <see cref="DmMigrator.MigrateSchemasAsync"/> does, can deadlock on the catalog. The database rolls
    /// the victim's transaction back, so nothing of that run is kept, and running it again is what the error asks
    /// for. On MySQL, which commits each change as it is made, the next run starts from what the first one did.
    /// Each retry is reported as <see cref="DmMigrationEventKind.Retrying"/>.
    /// </remarks>
    public int DeadlockRetries { get; set; } = 3;

    /// <summary>
    /// Gets or sets a value indicating whether existing columns are altered in the ways that cannot lose data:
    /// a longer length, more precision, allowing nulls. See <see cref="Models.DmColumnAlteration"/>.
    /// </summary>
    public bool ApplySafeAlterations { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the migrator drops what the application declares as dropped: columns,
    /// constraints and indexes in its models, and tables with <see cref="DmMigrator.DropTable(string)"/>. Nothing else is
    /// ever dropped.
    /// </summary>
    public bool ApplyDrops { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the migrator replaces an index that differs from the one with the same name in
    /// the model, for example because you added a condition to it. If the database refuses the new index, the old one stays.
    /// </summary>
    /// <remarks>
    /// Building an index can take a while and block writes to a large table. When false, the difference is reported in
    /// <see cref="Models.DmTableReconciliationResult.Drift"/>, and the old index stays.
    /// </remarks>
    public bool ReplaceIndexes { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the migrator changes a generated column whose expression differs from the one in
    /// the model. If the database refuses the new expression, the old one stays.
    /// </summary>
    /// <remarks>
    /// When the values are stored, the database calculates every row again, which can take a while and block a large table.
    /// When false, the difference is reported in <see cref="Models.DmTableReconciliationResult.Drift"/>, and the old
    /// expression stays.
    /// </remarks>
    public bool UpdateGeneratedColumns { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the migrator changes the collation of a column when the model declares another
    /// one. By default, it only reports the difference in <see cref="Models.DmTableReconciliationResult.Drift"/>.
    /// </summary>
    /// <remarks>
    /// Another collation can make two values equal, such as "ANNA" and "anna". The database refuses it when that gives two
    /// equal rows in a unique index. It also builds the indexes that use the column again, which can take a while and block a
    /// large table.
    /// </remarks>
    public bool UpdateCollations { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the migrator changes the comment of a table or column when the model declares
    /// another one. The default is true. Otherwise it reports the difference in
    /// <see cref="Models.DmTableReconciliationResult.Drift"/>.
    /// </summary>
    public bool UpdateComments { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether a run that leaves any table blocked throws a
    /// <see cref="DmMigrationException"/> once its work is saved. When false, blocked tables are reported in the
    /// result and tried again on the next run.
    /// </summary>
    public bool ThrowOnBlocked { get; set; }

    /// <summary>
    /// Gets or sets who is recorded as having reconciled each table, such as a machine or user name.
    /// </summary>
    public string? AppliedBy { get; set; }

    /// <summary>
    /// Gets or sets a callback that receives what the migrator does as it does it.
    /// </summary>
    /// <example>
    /// <code>
    /// Log = e => logger.Log(e.Level switch
    /// {
    ///     DmMigrationEventLevel.Debug => LogLevel.Debug,
    ///     DmMigrationEventLevel.Warning => LogLevel.Warning,
    ///     _ => LogLevel.Information,
    /// }, "{Message}", e.Message),
    /// </code>
    /// </example>
    public Action<DmMigrationEvent>? Log { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the messages for <see cref="Log"/> name what a model declares for another
    /// database, such as a PostgreSQL policy on SQL Server. When false, only
    /// <see cref="Models.DmTableReconciliationResult.IgnoredProviderElements"/> lists it.
    /// </summary>
    public bool LogIgnoredProviderElements { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="Log"/> receives a message for each index that this database can have
    /// only without a part of it, such as its condition on MySQL, or not at all. When false, only
    /// <see cref="Models.DmTableReconciliationResult.ReducedIndexes"/> and
    /// <see cref="Models.DmTableReconciliationResult.Blocked"/> list them.
    /// </summary>
    public bool LogUnsupportedIndexes { get; set; } = true;

    /// <summary>
    /// Copies the options for another schema's ledger.
    /// </summary>
    /// <param name="schemaName">The schema the copy's ledger lives in.</param>
    /// <returns>The copy.</returns>
    internal DmMigrationOptions ForSchema(string? schemaName)
    {
        var copy = (DmMigrationOptions)MemberwiseClone();
        copy.SchemaName = schemaName;

        // Each schema's run has its own lock, as it has its own ledger; a lock name given for all of them is made
        // the schema's own, so that they can run at once.
        copy.LockName = LockName is null ? null : $"{LockName}\n{schemaName}";
        return copy;
    }
}
