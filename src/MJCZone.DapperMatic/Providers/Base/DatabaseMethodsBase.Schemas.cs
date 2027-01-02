using System.Data;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual bool SupportsSchemaRenames => SupportsSchemas;

    /// <summary>
    /// Checks if a schema exists in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The name of the schema.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the schema exists, otherwise false.</returns>
    public virtual async Task<bool> DoesSchemaExistAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!SupportsSchemas)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(schemaName))
        {
            throw new ArgumentException("Schema name is required.", nameof(schemaName));
        }

        var names = await GetSchemaNamesAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false);
        return FindNamed(names, n => n, schemaName) is not null;
    }

    /// <summary>
    /// Creates a schema if it does not exist in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The name of the schema.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the schema was created, otherwise false.</returns>
    public virtual async Task<bool> CreateSchemaIfNotExistsAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!SupportsSchemas)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(schemaName))
        {
            throw new ArgumentException("Schema name is required.", nameof(schemaName));
        }

        RequireSupportedName("schema", schemaName);

        if (await DoesSchemaExistAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var sql = SqlCreateSchema(schemaName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Retrieves the list of schema names from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaNameFilter">The schema name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of schema names.</returns>
    public virtual async Task<List<string>> GetSchemaNamesAsync(
        IDbConnection db,
        string? schemaNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!SupportsSchemas)
        {
            return [];
        }

        var (sql, parameters) = SqlGetSchemaNames(schemaNameFilter);

        return await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a schema if it exists in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The name of the schema.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the schema was dropped, otherwise false.</returns>
    public virtual async Task<bool> DropSchemaIfExistsAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!SupportsSchemas)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(schemaName))
        {
            throw new ArgumentException("Schema name is required.", nameof(schemaName));
        }

        if (
            await FindStoredSchemaNameAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false)
            is not { } storedName
        )
        {
            return false;
        }

        var sql = SqlDropSchema(storedName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameSchemaIfExistsAsync(
        IDbConnection db,
        string schemaName,
        string newSchemaName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!SupportsSchemas)
        {
            return false;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);
        ArgumentException.ThrowIfNullOrWhiteSpace(newSchemaName);
        RequireSupportedName("schema", newSchemaName);

        var newName = NormalizeName(newSchemaName);
        var storedName = await FindStoredSchemaNameAsync(db, schemaName, tx, cancellationToken).ConfigureAwait(false);
        if (storedName is null || storedName.Equals(newName, StringComparison.Ordinal))
        {
            return false;
        }

        // The schema itself can have the new name in another case
        var schemaNames = await GetSchemaNamesAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        if (
            schemaNames.Exists(n =>
                !n.Equals(storedName, StringComparison.Ordinal) && n.Equals(newName, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameSchema(storedName, newSchemaName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Finds the one schema that a name means, to drop or rename it. The name is not a pattern, and every character of it counts.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The name of the schema.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The name exactly as it is stored, or null if there is no such schema.</returns>
    /// <exception cref="ArgumentException">Several schemas have this name in another case, and none has it as it is given.</exception>
    /// <remarks>
    /// The name that DapperMatic gives a schema comes first, because that is the schema that every other method uses for this name.
    /// </remarks>
    protected virtual async Task<string?> FindStoredSchemaNameAsync(
        IDbConnection db,
        string schemaName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // Not with a filter, which is a pattern
        var found = (await GetSchemaNamesAsync(db, null, tx, cancellationToken).ConfigureAwait(false)).FindAll(n =>
            n.Equals(schemaName, StringComparison.OrdinalIgnoreCase)
        );
        var storedName =
            found.Find(n => n.Equals(NormalizeName(schemaName), StringComparison.Ordinal))
            ?? found.Find(n => n.Equals(schemaName, StringComparison.Ordinal));
        if (storedName is null && found.Count > 1)
        {
            throw new ArgumentException(
                $"The schema name '{schemaName}' can mean {string.Join(" or ", found.Select(n => $"'{n}'"))}. Give the exact name.",
                nameof(schemaName)
            );
        }

        return storedName ?? found.FirstOrDefault();
    }
}
