using System.Collections.Concurrent;
using System.Reflection;
using MJCZone.DapperMatic.DataAnnotations;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Creates and caches the <see cref="DmSequence"/> of a class with a <see cref="DmSequenceAttribute"/>.
/// </summary>
public static class DmSequenceFactory
{
    private static readonly ConcurrentDictionary<Type, DmSequence> Cache = new();

    /// <summary>
    /// Gets the sequence that a class describes.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>The sequence, or null if the class has no <see cref="DmSequenceAttribute"/>.</returns>
    public static DmSequence? GetSequence(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (Cache.TryGetValue(type, out var sequence))
        {
            return sequence;
        }

        if (type.GetCustomAttribute<DmSequenceAttribute>() is not { } attribute)
        {
            return null;
        }

        return Cache.GetOrAdd(
            type,
            new DmSequence(
                string.IsNullOrWhiteSpace(attribute.SchemaName) ? null : attribute.SchemaName,
                string.IsNullOrWhiteSpace(attribute.SequenceName) ? type.Name : attribute.SequenceName,
                attribute.StartValue,
                attribute.IncrementBy,
                attribute.MinValue,
                attribute.MaxValue,
                attribute.IsCycling,
                attribute.CacheSize,
                attribute.DotnetType,
                attribute.PreviousNames
            )
        );
    }

    /// <summary>
    /// Gets the sequence of a class, which must have a <see cref="DmSequenceAttribute"/>.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>The sequence.</returns>
    /// <exception cref="InvalidOperationException">The class has no <see cref="DmSequenceAttribute"/>.</exception>
    internal static DmSequence GetRequiredSequence(Type type) =>
        GetSequence(type) ?? throw new InvalidOperationException($"Type '{type.Name}' has no [DmSequence] attribute.");
}
