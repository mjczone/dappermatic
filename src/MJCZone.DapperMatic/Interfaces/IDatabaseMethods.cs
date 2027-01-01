using System.Data;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Defines methods for interacting with a database.
/// </summary>
public interface IDatabaseMethods
    : IDatabaseTableMethods,
        IDatabaseColumnMethods,
        IDatabaseIndexMethods,
        IDatabaseCheckConstraintMethods,
        IDatabaseDefaultConstraintMethods,
        IDatabasePrimaryKeyConstraintMethods,
        IDatabaseUniqueConstraintMethods,
        IDatabaseForeignKeyConstraintMethods,
        IDatabaseSchemaMethods,
        IDatabaseViewMethods,
        IDatabaseSequenceMethods,
        IDatabaseFunctionMethods,
        IDatabaseTriggerMethods,
        IDatabaseMigrationMethods,
        IDatabaseSessionMethods
{
    /// <summary>
    /// Gets the type of the database provider.
    /// </summary>
    DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets the provider type map.
    /// </summary>
    IDbProviderTypeMap ProviderTypeMap { get; }

    /// <summary>
    /// Gets a value indicating whether the database supports schemas.
    /// </summary>
    bool SupportsSchemas { get; }

    /// <summary>
    /// Gets a value indicating whether the database can rename a schema.
    /// </summary>
    bool SupportsSchemaRenames { get; }

    /// <summary>
    /// Gets a value indicating whether the database keeps comments of tables and columns.
    /// </summary>
    bool SupportsComments { get; }

    /// <summary>
    /// Gets a value indicating whether the database keeps the name of a primary key. If not, a name that you give it is ignored, and it cannot be renamed.
    /// </summary>
    bool SupportsPrimaryKeyNames { get; }

    /// <summary>
    /// Gets a value indicating whether the database has session values, which <see cref="Security.DmSession"/> sets.
    /// </summary>
    bool SupportsSessionValues { get; }

    /// <summary>
    /// Determines whether the database supports check constraints.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating support for check constraints.</returns>
    Task<bool> SupportsCheckConstraintsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether the database supports a condition on an index, such as <c>WHERE deleted_at IS NULL</c>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    Task<bool> SupportsIndexConditionsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether the database supports an expression as a key of an index, such as <c>lower(email)</c>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    Task<bool> SupportsIndexExpressionsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether the database supports included columns, which an index stores besides its keys.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    Task<bool> SupportsIncludedColumnsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether the database supports descending keys in an index. A server without them accepts <c>DESC</c> and ignores it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    Task<bool> SupportsDescendingIndexesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether the database supports ordered keys in constraints.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating support for ordered keys in constraints.</returns>
    Task<bool> SupportsOrderedKeysInConstraintsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the version of the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the database version.</returns>
    Task<Version> GetDatabaseVersionAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the .NET type descriptor from the SQL type.
    /// </summary>
    /// <param name="sqlType">The SQL type.</param>
    /// <returns>The .NET type descriptor.</returns>
    DotnetTypeDescriptor GetDotnetTypeFromSqlType(string sqlType);

    /// <summary>
    /// Gets the SQL type from the .NET type descriptor.
    /// </summary>
    /// <param name="descriptor">The .NET type descriptor.</param>
    /// <returns>The SQL type.</returns>
    string GetSqlTypeFromDotnetType(DotnetTypeDescriptor descriptor);

    /// <summary>
    /// Gets the available data types for this database provider.
    /// </summary>
    /// <param name="includeAdvanced">If true, includes advanced/specialized types; otherwise, only common types.</param>
    /// <returns>A collection of available data types.</returns>
    IEnumerable<Models.DataTypeInfo> GetAvailableDataTypes(bool includeAdvanced = false);

    /// <summary>
    /// Discovers custom data types from the database (e.g., user-defined types, domains, enums).
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains custom data types.</returns>
    Task<IEnumerable<Models.DataTypeInfo>> DiscoverCustomDataTypesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}
