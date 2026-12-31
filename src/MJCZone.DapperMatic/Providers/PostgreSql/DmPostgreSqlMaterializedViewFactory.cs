using System.Collections.Concurrent;
using System.Reflection;
using MJCZone.DapperMatic.DataAnnotations;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Creates and caches the materialized view that a class describes with <c>[DmPostgreSqlMaterializedView]</c>.
/// </summary>
public static class DmPostgreSqlMaterializedViewFactory
{
    private static readonly ConcurrentDictionary<Type, DmPostgreSqlMaterializedView?> Cache = new();

    /// <summary>
    /// Gets the materialized view that a class describes.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>The view, or null when the class has no such attribute.</returns>
    public static DmPostgreSqlMaterializedView? GetMaterializedView(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Cache.GetOrAdd(
            type,
            t =>
            {
                if (t.GetCustomAttribute<DmPostgreSqlMaterializedViewAttribute>() is not { } attribute)
                {
                    return null;
                }

                var schemaName = string.IsNullOrWhiteSpace(attribute.SchemaName) ? null : attribute.SchemaName;
                var viewName = string.IsNullOrWhiteSpace(attribute.ViewName) ? t.Name : attribute.ViewName;
                return new DmPostgreSqlMaterializedView(
                    schemaName,
                    viewName,
                    attribute.Definition.Trim(),
                    DmTableFactory.GetIndexes(t, schemaName, viewName),
                    attribute.IsPopulated,
                    attribute.Options
                );
            }
        );
    }

    /// <summary>
    /// Gets the materialized view that a class describes, which must have the attribute.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>The view.</returns>
    /// <exception cref="InvalidOperationException">The class has no such attribute.</exception>
    internal static DmPostgreSqlMaterializedView GetRequiredMaterializedView(Type type) =>
        GetMaterializedView(type)
        ?? throw new InvalidOperationException($"Type '{type.Name}' has no [DmPostgreSqlMaterializedView] attribute.");
}
