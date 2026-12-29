using System.Data;
using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a hook added with <see cref="DmMigrator.BeforeChanges(Func{DmMigrationHookContext, Task})"/> or
/// <see cref="DmMigrator.AfterChanges(Func{DmMigrationHookContext, Task})"/> receives.
/// </summary>
public sealed class DmMigrationHookContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMigrationHookContext"/> class.
    /// </summary>
    internal DmMigrationHookContext() { }

    /// <summary>
    /// Gets the migrator's open connection. Pass <see cref="Transaction"/> to every call that uses it.
    /// </summary>
    public required IDbConnection Connection { get; init; }

    /// <summary>
    /// Gets the run's transaction, or null on MySQL and MariaDB, where a run has none. Do not commit it or roll it back.
    /// </summary>
    public required IDbTransaction? Transaction { get; init; }

    /// <summary>
    /// Gets the database provider.
    /// </summary>
    public required DbProviderType ProviderType { get; init; }

    /// <summary>
    /// Gets the model of the table that the migrator checks.
    /// </summary>
    public required DmTable Table { get; init; }

    /// <summary>
    /// Gets the class the model comes from, or null when the table was registered as a <see cref="DmTable"/>.
    /// </summary>
    public required Type? ModelType { get; init; }

    /// <summary>
    /// Gets what the migrator changed in the table. Null in a hook that runs before the changes.
    /// </summary>
    public DmTableReconciliationResult? Reconciliation { get; init; }

    /// <summary>
    /// Gets the cancellation token passed to the migrator.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// Gets the table's schema, or null for the database's default schema. In
    /// <see cref="DmMigrator.MigrateSchemasAsync"/> this is the schema being migrated.
    /// </summary>
    public string? SchemaName => Table.SchemaName;

    /// <summary>
    /// Gets the table's name.
    /// </summary>
    public string TableName => Table.TableName;

    /// <summary>
    /// Runs a SQL command on the migrator's connection and in its transaction.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="parameters">The parameters, as Dapper takes them.</param>
    /// <returns>The number of rows affected.</returns>
    public Task<int> ExecuteAsync(string sql, object? parameters = null) =>
        Connection.ExecuteAsync(new CommandDefinition(sql, parameters, Transaction, cancellationToken: CancellationToken));
}
