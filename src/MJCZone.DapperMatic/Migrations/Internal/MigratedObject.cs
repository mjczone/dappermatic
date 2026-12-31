using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MJCZone.DapperMatic.Interfaces;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// A sequence, function or view that is registered with a migrator.
/// </summary>
internal abstract class MigratedObject
{
    /// <summary>
    /// Gets what it is, in lowercase.
    /// </summary>
    public abstract string Kind { get; }

    /// <summary>
    /// Gets its schema, or null for the default one.
    /// </summary>
    public abstract string? SchemaName { get; }

    /// <summary>
    /// Gets its name.
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    /// Gets the names it had before.
    /// </summary>
    public virtual IReadOnlyList<string> PreviousNames => [];

    /// <summary>
    /// Gets the class that describes it, or null.
    /// </summary>
    public Type? ModelType { get; protected init; }

    /// <summary>
    /// Gets a value indicating whether it is created before the tables, which can use it.
    /// </summary>
    public virtual bool ComesBeforeTables => false;

    /// <summary>
    /// Gets a value indicating whether it can be dropped and created again when a table that it uses changes.
    /// </summary>
    public virtual bool CanStepAside => false;

    /// <summary>
    /// Tells whether a kind of database can have it.
    /// </summary>
    /// <param name="providerType">The kind of database.</param>
    /// <returns>False if it is for another one, which is then the only one to see it.</returns>
    public virtual bool IsFor(DbProviderType providerType) => true;

    /// <summary>
    /// Copies it into a schema.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <returns>The copy.</returns>
    public abstract MigratedObject InSchema(string schemaName);

    /// <summary>
    /// Creates it, or changes it when it exists.
    /// </summary>
    /// <param name="methods">The methods of the database.</param>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What was done.</returns>
    public abstract Task<DmObjectMigrationOutcome> ApplyAsync(
        IDatabaseMethods methods,
        IDbConnection db,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Computes the SHA-256 hash of everything that is declared.
    /// </summary>
    /// <param name="providerType">The kind of database.</param>
    /// <returns>The hash, in lowercase hexadecimal.</returns>
    public string GetFingerprint(DbProviderType providerType)
    {
        // Each value has its length in front, so that two values never read as one
        var text = new StringBuilder("dm-object-fingerprint/1\n");
        foreach (var (name, value) in GetFacets(providerType).Prepend(new("kind", Kind)))
        {
            text.Append(name).Append('=');
            _ = value is null
                ? text.Append('-')
                : text.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
            text.Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>
    /// Gets everything that is declared, except its schema and name, which are its key.
    /// </summary>
    /// <param name="providerType">The kind of database.</param>
    /// <returns>The names and values.</returns>
    protected abstract IEnumerable<KeyValuePair<string, string?>> GetFacets(DbProviderType providerType);
}
