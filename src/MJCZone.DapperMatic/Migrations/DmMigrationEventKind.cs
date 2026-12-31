namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a <see cref="DmMigrationEvent"/> reports.
/// </summary>
public enum DmMigrationEventKind
{
    /// <summary>
    /// The ledger table did not exist and was created.
    /// </summary>
    LedgerCreated,

    /// <summary>
    /// The migrator is waiting for another instance to finish.
    /// </summary>
    WaitingForLock,

    /// <summary>
    /// The migrator holds the lock.
    /// </summary>
    LockAcquired,

    /// <summary>
    /// A table's model matches the fingerprint recorded for it, so it was not reconciled.
    /// </summary>
    TableUnchanged,

    /// <summary>
    /// A table's model is one a newer model renamed or dropped things from, so it was not reconciled.
    /// </summary>
    TableSuperseded,

    /// <summary>
    /// A table was reconciled and its fingerprint recorded.
    /// </summary>
    TableReconciled,

    /// <summary>
    /// A table was reconciled but something was blocked, so its fingerprint was not recorded and it will be
    /// reconciled again on the next run.
    /// </summary>
    TablePending,

    /// <summary>
    /// The model declares an index that this database can have only without a part of it, or not at all.
    /// </summary>
    IndexNotSupported,

    /// <summary>
    /// A table declared as dropped was dropped.
    /// </summary>
    TableDropped,

    /// <summary>
    /// A table declared as dropped could not be dropped. The next run tries again.
    /// </summary>
    TableDropPending,

    /// <summary>
    /// The database chose the run as the victim of a deadlock and rolled it back; it is run again, as
    /// <see cref="DmMigrationOptions.DeadlockRetries"/> allows.
    /// </summary>
    Retrying,

    /// <summary>
    /// The declaration of a sequence, function or view did not change.
    /// </summary>
    ObjectUnchanged,

    /// <summary>
    /// A newer declaration of a sequence, function or view replaced this one.
    /// </summary>
    ObjectSuperseded,

    /// <summary>
    /// A sequence, function or view was created or changed.
    /// </summary>
    ObjectApplied,

    /// <summary>
    /// The database refused a sequence, function or view. The next run tries again.
    /// </summary>
    ObjectPending,

    /// <summary>
    /// The database cannot have a registered sequence, function or view.
    /// </summary>
    ObjectNotSupported,

    /// <summary>
    /// A sequence, function or view declared as dropped was dropped.
    /// </summary>
    ObjectDropped,

    /// <summary>
    /// A sequence, function or view declared as dropped could not be dropped. The next run tries again.
    /// </summary>
    ObjectDropPending,

    /// <summary>
    /// The run finished.
    /// </summary>
    Completed,
}
