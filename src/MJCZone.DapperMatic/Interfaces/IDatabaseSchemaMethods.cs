using System.Data;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Provides database methods for database operations.
/// </summary>
public interface IDatabaseSchemaMethods
{
    /// <summary>
    /// Gets the schema-qualified identifier name.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The schema-qualified identifier name.</returns>
    string GetSchemaQualifiedIdentifierName(string? schemaName, string tableName);

    /// <summary>
    /// Creates the schema if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating success.</returns>
    Task<bool> CreateSchemaIfNotExistsAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks if the schema exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating existence.</returns>
    Task<bool> DoesSchemaExistAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the schema names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaNameFilter">The schema name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a list of schema names.</returns>
    Task<List<string>> GetSchemaNamesAsync(
        IDbConnection db,
        string? schemaNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops the schema if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating success.</returns>
    /// <exception cref="ArgumentException">The name is empty, or several schemas have it in another case.</exception>
    /// <exception cref="NotSupportedException">It is a schema that SQL Server cannot drop, such as <c>dbo</c>.</exception>
    Task<bool> DropSchemaIfExistsAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a schema, with everything in it, if it exists. Only PostgreSQL can do this.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The current name.</param>
    /// <param name="newSchemaName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if it was renamed; false if it does not exist, if it has the new name already, if another schema has the new name, or if the
    /// database has no schemas.
    /// </returns>
    /// <exception cref="NotSupportedException">
    /// The database is SQL Server, which cannot rename a schema. Only thrown if the schema exists and no other schema has the new name.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The new name is empty or has an unsupported character, or several schemas have the current name in another case.
    /// </exception>
    Task<bool> RenameSchemaIfExistsAsync(
        IDbConnection db,
        string schemaName,
        string newSchemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}
