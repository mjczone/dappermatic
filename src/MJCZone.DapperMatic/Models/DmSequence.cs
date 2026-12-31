using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A sequence, which gives out numbers that are not tied to one column.
/// </summary>
/// <remarks>PostgreSQL, SQL Server and MariaDB have sequences. MySQL and SQLite do not.</remarks>
[Serializable]
public class DmSequence
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSequence"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmSequence() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmSequence"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the sequence, or null for the default schema.</param>
    /// <param name="sequenceName">The name of the sequence.</param>
    /// <param name="startValue">The first number. The default is 1, or -1 for a sequence that counts down.</param>
    /// <param name="incrementBy">The step between two numbers. A negative step counts down.</param>
    /// <param name="minValue">The lowest number. See <see cref="MinValue"/> for the default.</param>
    /// <param name="maxValue">The highest number. See <see cref="MaxValue"/> for the default.</param>
    /// <param name="isCycling">Whether the sequence starts again after its last number.</param>
    /// <param name="cacheSize">How many numbers the server prepares in memory. See <see cref="CacheSize"/>.</param>
    /// <param name="dotnetType">The type of the numbers. The default is <see cref="long"/>.</param>
    /// <param name="previousNames">Names the sequence had before.</param>
    [SetsRequiredMembers]
    public DmSequence(
        string? schemaName,
        string sequenceName,
        long? startValue = null,
        long incrementBy = 1,
        long? minValue = null,
        long? maxValue = null,
        bool isCycling = false,
        int? cacheSize = null,
        Type? dotnetType = null,
        IEnumerable<string>? previousNames = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sequenceName);
        SchemaName = schemaName;
        SequenceName = sequenceName;
        StartValue = startValue;
        IncrementBy = incrementBy;
        MinValue = minValue;
        MaxValue = maxValue;
        IsCycling = isCycling;
        CacheSize = cacheSize;
        DotnetType = dotnetType ?? typeof(long);
        PreviousNames = [.. previousNames ?? []];
    }

    /// <summary>
    /// Gets or sets the schema of the sequence, or null for the default schema.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the name of the sequence.
    /// </summary>
    public required string SequenceName { get; set; }

    /// <summary>
    /// Gets or sets the type of the numbers: <see cref="short"/>, <see cref="int"/> or <see cref="long"/>. SQL Server also has
    /// <see cref="byte"/> and <see cref="decimal"/>. MariaDB has only one type, so there it sets the limits.
    /// </summary>
    public Type DotnetType { get; set; } = typeof(long);

    /// <summary>
    /// Gets or sets the first number. Null is the lowest number, or the highest one for a sequence that counts down.
    /// </summary>
    /// <remarks>A sequence that exists does not change its start, because it has given out numbers already.</remarks>
    public long? StartValue { get; set; }

    /// <summary>
    /// Gets or sets the step between two numbers. A negative step counts down.
    /// </summary>
    public long IncrementBy { get; set; } = 1;

    /// <summary>
    /// Gets or sets the lowest number. Null is 1, or the lowest number of the type for a sequence that counts down.
    /// </summary>
    public long? MinValue { get; set; }

    /// <summary>
    /// Gets or sets the highest number. Null is the highest number of the type, or -1 for a sequence that counts down.
    /// </summary>
    public long? MaxValue { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the sequence starts again after its last number.
    /// </summary>
    public bool IsCycling { get; set; }

    /// <summary>
    /// Gets or sets how many numbers the server prepares in memory. Null is the default of the database, and 0 is none. A server
    /// that stops can lose the numbers it prepared, which leaves a gap.
    /// </summary>
    public int? CacheSize { get; set; }

    /// <summary>
    /// Gets or sets names the sequence had before. The migrator renames a sequence that still has one of them.
    /// </summary>
    public List<string> PreviousNames { get; set; } = [];

    /// <summary>
    /// Gets or sets what the database has that this model cannot describe, or null.
    /// </summary>
    internal string? OtherFeatures { get; set; }
}
