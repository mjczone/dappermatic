using System.Data;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region IDatabaseSchemaMethods

    /// <summary>
    /// Determines whether the database supports schemas.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>True if the database supports schemas; otherwise, false.</returns>
    public static bool SupportsSchemas(this IDbConnection db)
    {
        return Database(db).SupportsSchemas;
    }

    /// <summary>
    /// Determines whether the database can rename a schema.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>True if it can; otherwise, false.</returns>
    public static bool SupportsSchemaRenames(this IDbConnection db)
    {
        return Database(db).SupportsSchemaRenames;
    }

    /// <summary>
    /// Gets the schema-qualified table name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The schema-qualified table name.</returns>
    public static string GetSchemaQualifiedTableName(this IDbConnection db, string? schemaName, string tableName)
    {
        return Database(db).GetSchemaQualifiedIdentifierName(schemaName, tableName);
    }

    /// <summary>
    /// Quotes an identifier, such as a column name, the way the provider quotes identifiers.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="identifier">The identifier.</param>
    /// <returns>
    /// The identifier in the provider's quote characters, keeping only its letters, digits and underscores, so the
    /// result can never carry SQL of its own.
    /// </returns>
    public static string GetQuotedIdentifier(this IDbConnection db, string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        return Database(db) is Providers.Base.DatabaseMethodsBase methods
            ? string.Empty.ToQuotedIdentifier(methods.QuoteChars, identifier)
            : throw new NotSupportedException($"{db.GetType().Name} has no identifier quoting DapperMatic knows.");
    }

    /// <summary>
    /// Determines whether the database supports check constraints asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports check constraints; otherwise, false.</returns>
    public static async Task<bool> SupportsCheckConstraintsAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).SupportsCheckConstraintsAsync(db, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database supports ordered keys in constraints asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports ordered keys in constraints; otherwise, false.</returns>
    public static async Task<bool> SupportsOrderedKeysInConstraintsAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .SupportsOrderedKeysInConstraintsAsync(db, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database supports a condition on an index, such as <c>WHERE deleted_at IS NULL</c>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    public static async Task<bool> SupportsIndexConditionsAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).SupportsIndexConditionsAsync(db, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database supports an expression as a key of an index, such as <c>lower(email)</c>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    public static async Task<bool> SupportsIndexExpressionsAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).SupportsIndexExpressionsAsync(db, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database supports included columns, which an index stores besides its keys.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    public static async Task<bool> SupportsIncludedColumnsAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).SupportsIncludedColumnsAsync(db, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database supports descending keys in an index. A server without them accepts <c>DESC</c> and ignores it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the database supports them; otherwise, false.</returns>
    public static async Task<bool> SupportsDescendingIndexesAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).SupportsDescendingIndexesAsync(db, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the schema if it does not exist asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the schema was created; otherwise, false.</returns>
    public static async Task<bool> CreateSchemaIfNotExistsAsync(
        this IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreateSchemaIfNotExistsAsync(db, schemaName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the schema exists asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the schema exists; otherwise, false.</returns>
    public static async Task<bool> DoesSchemaExistAsync(
        this IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).DoesSchemaExistAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the schema names asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaNameFilter">The schema name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of schema names.</returns>
    public static async Task<List<string>> GetSchemaNamesAsync(
        this IDbConnection db,
        string? schemaNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetSchemaNamesAsync(db, schemaNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the schema if it exists asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the schema was dropped; otherwise, false.</returns>
    /// <exception cref="ArgumentException">The name is empty, or several schemas have it in another case.</exception>
    /// <exception cref="NotSupportedException">It is a schema that SQL Server cannot drop, such as <c>dbo</c>.</exception>
    public static async Task<bool> DropSchemaIfExistsAsync(
        this IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).DropSchemaIfExistsAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false);
    }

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
    public static async Task<bool> RenameSchemaIfExistsAsync(
        this IDbConnection db,
        string schemaName,
        string newSchemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .RenameSchemaIfExistsAsync(db, schemaName, newSchemaName, tx, cancellationToken)
            .ConfigureAwait(false);
    }
    #endregion // IDatabaseSchemaMethods
}
