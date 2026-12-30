using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Interfaces;

namespace MJCZone.DapperMatic.Providers;

/// <summary>
/// Provides methods for registering and retrieving database method factories.
/// </summary>
public static class DatabaseMethodsProvider
{
    private static readonly ConcurrentDictionary<DbProviderType, IDatabaseMethodsFactory> NativeFactories = new()
    {
        [DbProviderType.Sqlite] = new Sqlite.SqliteMethodsFactory(),
        [DbProviderType.SqlServer] = new SqlServer.SqlServerMethodsFactory(),
        [DbProviderType.MySql] = new MySql.MySqlMethodsFactory(),
        [DbProviderType.PostgreSql] = new PostgreSql.PostgreSqlMethodsFactory(),
    };

    private static readonly ConcurrentDictionary<string, IDatabaseMethodsFactory> CustomFactories = new();

    // The factories above can be replaced, by ones that may not know their drivers' errors.
    private static readonly IDatabaseMethodsFactory[] BuiltInFactories = [.. NativeFactories.Values];

    /// <summary>
    /// Registers a custom database methods factory.
    /// </summary>
    /// <param name="name">The name of the custom factory.</param>
    /// <param name="factory">The custom factory to register.</param>
    public static void RegisterFactory(string name, IDatabaseMethodsFactory factory)
    {
        CustomFactories.TryAdd(name.ToLowerInvariant(), factory);
    }

    /// <summary>
    /// Registers a database methods factory for a specific provider type.
    /// </summary>
    /// <param name="providerType">The provider type.</param>
    /// <param name="factory">The factory to register.</param>
    public static void RegisterFactory(DbProviderType providerType, IDatabaseMethodsFactory factory)
    {
        if (providerType == DbProviderType.Other)
        {
            RegisterFactory(Guid.NewGuid().ToString(), factory);
            return;
        }

        NativeFactories.AddOrUpdate(providerType, factory, (_, _) => factory);
    }

    /// <summary>
    /// Gets the database methods for a given database connection.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>The database methods.</returns>
    /// <exception cref="NotSupportedException">Thrown when no factory is found for the connection type.</exception>
    public static IDatabaseMethods GetMethods(IDbConnection db)
    {
        foreach (var factory in CustomFactories.Values)
        {
            if (factory.SupportsConnection(db))
            {
                return factory.GetMethods(db);
            }
        }

        foreach (var factory in NativeFactories.Values)
        {
            if (factory.SupportsConnection(db))
            {
                return factory.GetMethods(db);
            }
        }

        throw new NotSupportedException($"No factory found for connection type {db.GetType().FullName}");
    }

    /// <summary>
    /// Gets the methods of DapperMatic itself for a kind of database, for work that needs no connection.
    /// </summary>
    /// <param name="providerType">The kind of database.</param>
    /// <returns>The methods.</returns>
    internal static Base.DatabaseMethodsBase GetBuiltInMethods(DbProviderType providerType) =>
        BuiltInFactories
            .OfType<DatabaseMethodsFactoryBase>()
            .Select(factory => factory.GetMethods())
            .OfType<Base.DatabaseMethodsBase>()
            .FirstOrDefault(methods => methods.ProviderType == providerType)
        ?? throw new NotSupportedException($"DapperMatic has no methods for {providerType}.");

    /// <summary>
    /// Classifies an error with the provider whose driver threw it.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <returns>The kind of error, or null when no provider recognizes the driver.</returns>
    internal static DmDatabaseErrorKind? ClassifyError(DbException error) =>
        CustomFactories
            .Values.Concat(NativeFactories.Values)
            .Concat(BuiltInFactories)
            .Select(factory => factory.ClassifyError(error))
            .FirstOrDefault(kind => kind is not null);
}
