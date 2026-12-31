using System.Collections.Concurrent;
using System.Reflection;
using MJCZone.DapperMatic.DataAnnotations;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Creates and caches the functions that a class describes with attributes such as <c>[DmPostgreSqlFunction]</c>.
/// </summary>
public static class DmProviderFunctionFactory
{
    private static readonly ConcurrentDictionary<Type, IReadOnlyList<DmProviderFunction>> Cache = new();

    /// <summary>
    /// Gets the functions that a class describes. It can have one for each database, or several.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>The functions. None when the class has no such attribute.</returns>
    public static IReadOnlyList<DmProviderFunction> GetFunctions(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Cache.GetOrAdd(
            type,
            t => [.. t.GetCustomAttributes<DmProviderFunctionAttribute>().Select(a => a.ToFunction())]
        );
    }

    /// <summary>
    /// Gets the only function that a class describes for a database.
    /// </summary>
    /// <typeparam name="TFunction">The functions of the database.</typeparam>
    /// <param name="type">The class.</param>
    /// <returns>The function.</returns>
    /// <exception cref="InvalidOperationException">The class describes none for the database, or several.</exception>
    internal static TFunction GetRequiredFunction<TFunction>(Type type)
        where TFunction : DmProviderFunction
    {
        List<TFunction> functions = [.. GetFunctions(type).OfType<TFunction>()];
        return functions.Count == 1
            ? functions[0]
            : throw new InvalidOperationException(
                $"Type '{type.Name}' must have one [{typeof(TFunction).Name}] attribute, and has {functions.Count}."
            );
    }
}
