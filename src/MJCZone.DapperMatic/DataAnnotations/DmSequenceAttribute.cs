using System.Globalization;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Describes a sequence with a class. PostgreSQL, SQL Server and MariaDB have sequences.
/// </summary>
/// <example>
/// [DmSequence(sequenceName: "invoice_numbers", startValue: 1000)]
/// public class InvoiceNumbers { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DmSequenceAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSequenceAttribute"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the sequence.</param>
    /// <param name="sequenceName">The name of the sequence. The default is the name of the class.</param>
    /// <param name="startValue">The first number, a whole number. The default is 1, or -1 for a sequence that counts down.</param>
    /// <param name="incrementBy">The step between two numbers. A negative step counts down.</param>
    /// <param name="minValue">The lowest number, a whole number.</param>
    /// <param name="maxValue">The highest number, a whole number.</param>
    /// <param name="isCycling">Whether the sequence starts again after its last number.</param>
    /// <param name="cacheSize">How many numbers the server prepares in memory. -1 is the default of the database, and 0 is none.</param>
    /// <param name="dotnetType">The type of the numbers. The default is <see cref="long"/>.</param>
    /// <param name="previousNames">Names the sequence had before.</param>
    /// <remarks>An attribute cannot take a <c>long?</c>, so three of the parameters are of type <see cref="object"/>.</remarks>
    public DmSequenceAttribute(
        string? schemaName = null,
        string? sequenceName = null,
        object? startValue = null,
        long incrementBy = 1,
        object? minValue = null,
        object? maxValue = null,
        bool isCycling = false,
        int cacheSize = -1,
        Type? dotnetType = null,
        string[]? previousNames = null
    )
    {
        SchemaName = schemaName;
        SequenceName = sequenceName;
        StartValue = ToNumber(startValue);
        IncrementBy = incrementBy;
        MinValue = ToNumber(minValue);
        MaxValue = ToNumber(maxValue);
        IsCycling = isCycling;
        CacheSize = cacheSize < 0 ? null : cacheSize;
        DotnetType = dotnetType;
        PreviousNames = previousNames ?? [];
    }

    /// <summary>
    /// Gets the schema of the sequence.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the name of the sequence, or null for the name of the class.
    /// </summary>
    public string? SequenceName { get; }

    /// <summary>
    /// Gets the first number, or null for the default.
    /// </summary>
    public long? StartValue { get; }

    /// <summary>
    /// Gets the step between two numbers.
    /// </summary>
    public long IncrementBy { get; }

    /// <summary>
    /// Gets the lowest number, or null for the default.
    /// </summary>
    public long? MinValue { get; }

    /// <summary>
    /// Gets the highest number, or null for the default.
    /// </summary>
    public long? MaxValue { get; }

    /// <summary>
    /// Gets a value indicating whether the sequence starts again after its last number.
    /// </summary>
    public bool IsCycling { get; }

    /// <summary>
    /// Gets how many numbers the server prepares in memory, or null for the default.
    /// </summary>
    public int? CacheSize { get; }

    /// <summary>
    /// Gets the type of the numbers, or null for <see cref="long"/>.
    /// </summary>
    public Type? DotnetType { get; }

    /// <summary>
    /// Gets names the sequence had before.
    /// </summary>
    public string[] PreviousNames { get; }

    private static long? ToNumber(object? value) =>
        value switch
        {
            null => null,
            sbyte or byte or short or ushort or int or uint or long => Convert.ToInt64(value, CultureInfo.InvariantCulture),
            _ => throw new ArgumentException($"'{value}' is not a whole number.", nameof(value)),
        };
}
