using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a migrator can manage on PostgreSQL only. Other databases ignore it.
/// </summary>
public static class DmMigratorExtensions
{
    /// <summary>
    /// Registers the materialized view that a class describes with <see cref="DmPostgreSqlMaterializedViewAttribute"/>. The run creates
    /// it, and changes it when the class changes.
    /// </summary>
    /// <typeparam name="T">The class.</typeparam>
    /// <param name="migrator">The migrator.</param>
    /// <returns>The same migrator.</returns>
    public static DmMigrator AddMaterializedView<T>(this DmMigrator migrator) => migrator.AddMaterializedView(typeof(T));

    /// <summary>
    /// Registers the materialized view that a class describes with <see cref="DmPostgreSqlMaterializedViewAttribute"/>.
    /// </summary>
    /// <param name="migrator">The migrator.</param>
    /// <param name="type">The class.</param>
    /// <returns>The same migrator.</returns>
    public static DmMigrator AddMaterializedView(this DmMigrator migrator, Type type)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.AddProviderObject(DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type), type);
    }

    /// <summary>
    /// Registers a materialized view.
    /// </summary>
    /// <param name="migrator">The migrator.</param>
    /// <param name="view">The view.</param>
    /// <returns>The same migrator.</returns>
    public static DmMigrator AddMaterializedView(this DmMigrator migrator, DmPostgreSqlMaterializedView view)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        ArgumentNullException.ThrowIfNull(view);
        return migrator.AddProviderObject(view, null);
    }

    /// <summary>
    /// Declares a materialized view that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="migrator">The migrator.</param>
    /// <param name="viewName">The view, in the default schema.</param>
    /// <returns>The same migrator.</returns>
    public static DmMigrator DropMaterializedView(this DmMigrator migrator, string viewName) =>
        migrator.DropMaterializedView(null, viewName);

    /// <summary>
    /// Declares a materialized view that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="migrator">The migrator.</param>
    /// <param name="schemaName">The schema of the view, or null for the default one.</param>
    /// <param name="viewName">The view.</param>
    /// <returns>The same migrator.</returns>
    public static DmMigrator DropMaterializedView(this DmMigrator migrator, string? schemaName, string viewName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.DropProviderObject(DbProviderType.PostgreSql, "materialized view", schemaName, viewName);
    }
}
