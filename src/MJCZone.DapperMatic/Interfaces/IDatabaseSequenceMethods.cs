using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Defines the methods for sequences.
/// </summary>
public interface IDatabaseSequenceMethods
{
    /// <summary>
    /// Determines whether the database has sequences. PostgreSQL, SQL Server and MariaDB have them.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the database has sequences; otherwise, <c>false</c>.</returns>
    Task<bool> SupportsSequencesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a sequence exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesSequenceExistAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a sequence.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sequence, or null if it does not exist.</returns>
    Task<DmSequence?> GetSequenceAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the sequences of a schema, without those that belong to an auto-incremented column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="sequenceNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sequences.</returns>
    Task<List<DmSequence>> GetSequencesAsync(
        IDbConnection db,
        string? schemaName,
        string? sequenceNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the sequences of a schema, without those that belong to an auto-incremented column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="sequenceNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetSequenceNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? sequenceNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a sequence if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="sequence">The sequence.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was created; otherwise, <c>false</c>.</returns>
    /// <exception cref="NotSupportedException">The database has no sequences.</exception>
    Task<bool> CreateSequenceIfNotExistsAsync(
        IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes a sequence to match its model, if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="sequence">The sequence as it must become. Its start does not change anything.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterSequenceIfExistsAsync(
        IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a sequence if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="newSequenceName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was renamed; otherwise, <c>false</c>.</returns>
    /// <remarks>SQL Server and MariaDB cannot rename a sequence that the default of a column uses.</remarks>
    Task<bool> RenameSequenceIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        string newSequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a sequence if it exists. A sequence that the default of a column uses cannot be dropped.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropSequenceIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}
