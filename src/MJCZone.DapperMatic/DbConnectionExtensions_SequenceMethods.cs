using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region IDatabaseSequenceMethods

    /// <summary>
    /// Determines whether the database has sequences. PostgreSQL, SQL Server and MariaDB have them.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the database has sequences; otherwise, <c>false</c>.</returns>
    public static async Task<bool> SupportsSequencesAsync(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).SupportsSequencesAsync(db, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks whether a sequence exists.
    /// </summary>
    /// <typeparam name="T">A class with a [DmSequence] attribute.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    public static Task<bool> DoesSequenceExistAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesSequenceExistAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Checks whether a sequence exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">A class with a [DmSequence] attribute.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    public static async Task<bool> DoesSequenceExistAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var sequence = DmSequenceFactory.GetRequiredSequence(type);
        return await Database(db)
            .DoesSequenceExistAsync(db, sequence.SchemaName, sequence.SequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks whether a sequence exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    public static async Task<bool> DoesSequenceExistAsync(
        this IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesSequenceExistAsync(db, schemaName, sequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a sequence if it does not exist.
    /// </summary>
    /// <typeparam name="T">A class with a [DmSequence] attribute.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was created; otherwise, <c>false</c>.</returns>
    public static Task<bool> CreateSequenceIfNotExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.CreateSequenceIfNotExistsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Creates a sequence if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">A class with a [DmSequence] attribute.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was created; otherwise, <c>false</c>.</returns>
    public static Task<bool> CreateSequenceIfNotExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.CreateSequenceIfNotExistsAsync(DmSequenceFactory.GetRequiredSequence(type), tx, cancellationToken);

    /// <summary>
    /// Creates a sequence if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="sequence">The sequence.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was created; otherwise, <c>false</c>.</returns>
    public static async Task<bool> CreateSequenceIfNotExistsAsync(
        this IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).CreateSequenceIfNotExistsAsync(db, sequence, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a sequence if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="startValue">The first number. The default is 1, or -1 for a sequence that counts down.</param>
    /// <param name="incrementBy">The step between two numbers. A negative step counts down.</param>
    /// <param name="minValue">The lowest number.</param>
    /// <param name="maxValue">The highest number.</param>
    /// <param name="isCycling">Whether the sequence starts again after its last number.</param>
    /// <param name="cacheSize">How many numbers the server prepares in memory. Null is the default of the database, and 0 is none.</param>
    /// <param name="dotnetType">The type of the numbers. The default is <see cref="long"/>.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was created; otherwise, <c>false</c>.</returns>
    public static Task<bool> CreateSequenceIfNotExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string sequenceName,
        long? startValue = null,
        long incrementBy = 1,
        long? minValue = null,
        long? maxValue = null,
        bool isCycling = false,
        int? cacheSize = null,
        Type? dotnetType = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        db.CreateSequenceIfNotExistsAsync(
            new DmSequence(
                schemaName,
                sequenceName,
                startValue,
                incrementBy,
                minValue,
                maxValue,
                isCycling,
                cacheSize,
                dotnetType
            ),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Changes a sequence to match its model, if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <typeparam name="T">A class with a [DmSequence] attribute.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    public static Task<bool> AlterSequenceIfExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.AlterSequenceIfExistsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Changes a sequence to match its model, if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">A class with a [DmSequence] attribute.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    public static Task<bool> AlterSequenceIfExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.AlterSequenceIfExistsAsync(DmSequenceFactory.GetRequiredSequence(type), tx, cancellationToken);

    /// <summary>
    /// Changes a sequence to match its model, if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="sequence">The sequence.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence exists; otherwise, <c>false</c>.</returns>
    public static async Task<bool> AlterSequenceIfExistsAsync(
        this IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).AlterSequenceIfExistsAsync(db, sequence, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets a sequence.
    /// </summary>
    /// <typeparam name="T">A class with a [DmSequence] attribute.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sequence, or null if it does not exist.</returns>
    public static Task<DmSequence?> GetSequenceAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetSequenceAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets a sequence.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">A class with a [DmSequence] attribute.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sequence, or null if it does not exist.</returns>
    public static async Task<DmSequence?> GetSequenceAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var sequence = DmSequenceFactory.GetRequiredSequence(type);
        return await Database(db)
            .GetSequenceAsync(db, sequence.SchemaName, sequence.SequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets a sequence.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sequence, or null if it does not exist.</returns>
    public static async Task<DmSequence?> GetSequenceAsync(
        this IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetSequenceAsync(db, schemaName, sequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the sequences of a schema, without those that belong to an auto-incremented column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="sequenceNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sequences.</returns>
    public static async Task<List<DmSequence>> GetSequencesAsync(
        this IDbConnection db,
        string? schemaName = null,
        string? sequenceNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetSequencesAsync(db, schemaName, sequenceNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of the sequences of a schema, without those that belong to an auto-incremented column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="sequenceNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public static async Task<List<string>> GetSequenceNamesAsync(
        this IDbConnection db,
        string? schemaName = null,
        string? sequenceNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetSequenceNamesAsync(db, schemaName, sequenceNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a sequence if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <typeparam name="T">A class with a [DmSequence] attribute.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="newSequenceName">The new name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was renamed; otherwise, <c>false</c>.</returns>
    public static Task<bool> RenameSequenceIfExistsAsync<T>(
        this IDbConnection db,
        string newSequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.RenameSequenceIfExistsAsync(typeof(T), newSequenceName, tx, cancellationToken);

    /// <summary>
    /// Renames a sequence if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">A class with a [DmSequence] attribute.</param>
    /// <param name="newSequenceName">The new name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was renamed; otherwise, <c>false</c>.</returns>
    public static async Task<bool> RenameSequenceIfExistsAsync(
        this IDbConnection db,
        Type type,
        string newSequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var sequence = DmSequenceFactory.GetRequiredSequence(type);
        return await Database(db)
            .RenameSequenceIfExistsAsync(db, sequence.SchemaName, sequence.SequenceName, newSequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a sequence if it exists. It goes on from the number it has reached.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="newSequenceName">The new name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was renamed; otherwise, <c>false</c>.</returns>
    public static async Task<bool> RenameSequenceIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string sequenceName,
        string newSequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .RenameSequenceIfExistsAsync(db, schemaName, sequenceName, newSequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a sequence if it exists. A sequence that the default of a column uses cannot be dropped.
    /// </summary>
    /// <typeparam name="T">A class with a [DmSequence] attribute.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was dropped; otherwise, <c>false</c>.</returns>
    public static Task<bool> DropSequenceIfExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropSequenceIfExistsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Drops a sequence if it exists. A sequence that the default of a column uses cannot be dropped.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">A class with a [DmSequence] attribute.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was dropped; otherwise, <c>false</c>.</returns>
    public static async Task<bool> DropSequenceIfExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var sequence = DmSequenceFactory.GetRequiredSequence(type);
        return await Database(db)
            .DropSequenceIfExistsAsync(db, sequence.SchemaName, sequence.SequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a sequence if it exists. A sequence that the default of a column uses cannot be dropped.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the sequence was dropped; otherwise, <c>false</c>.</returns>
    public static async Task<bool> DropSequenceIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropSequenceIfExistsAsync(db, schemaName, sequenceName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion // IDatabaseSequenceMethods
}
