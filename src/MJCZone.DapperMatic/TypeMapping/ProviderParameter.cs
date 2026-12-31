using System.Collections.Concurrent;
using System.Data;
using System.Reflection;

namespace MJCZone.DapperMatic.TypeMapping;

/// <summary>
/// Tells type handlers which driver a parameter belongs to, from the parameter's own type, without referencing
/// any driver.
/// </summary>
internal static class ProviderParameter
{
    private static readonly ConcurrentDictionary<(Type, string), Action<IDbDataParameter>?> NpgsqlDbTypeSetters =
        new();

    /// <summary>
    /// Determines whether a parameter belongs to Npgsql.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <returns>True for an Npgsql parameter.</returns>
    public static bool IsNpgsql(IDbDataParameter parameter) => TypeName(parameter).Contains("Npgsql", StringComparison.Ordinal);

    /// <summary>
    /// Determines whether a parameter belongs to Microsoft.Data.SqlClient or System.Data.SqlClient.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <returns>True for a SQL Server parameter.</returns>
    public static bool IsSqlServer(IDbDataParameter parameter) =>
        TypeName(parameter).Contains("SqlClient.SqlParameter", StringComparison.Ordinal);

    /// <summary>
    /// Determines whether a parameter belongs to MySql.Data or MySqlConnector.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <returns>True for a MySQL parameter.</returns>
    public static bool IsMySql(IDbDataParameter parameter) => TypeName(parameter).Contains("MySql", StringComparison.Ordinal);

    /// <summary>
    /// Determines whether a parameter belongs to System.Data.SQLite or Microsoft.Data.Sqlite.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <returns>True for a SQLite parameter.</returns>
    public static bool IsSqlite(IDbDataParameter parameter) =>
        TypeName(parameter).Contains("SQLite", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Sets a parameter to a text. <c>DynamicParameters</c> leaves the type of a parameter with a handler at
    /// <see cref="DbType.Object"/>, and SQL Server does not convert that to the type of a column.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <param name="text">The text, or null.</param>
    public static void SetText(IDbDataParameter parameter, string? text)
    {
        parameter.DbType = DbType.String;
        parameter.Value = (object?)text ?? DBNull.Value;
    }

    /// <summary>
    /// Sets an Npgsql parameter's <c>NpgsqlDbType</c>, such as <c>Jsonb</c>, found by reflection.
    /// </summary>
    /// <param name="parameter">An Npgsql parameter.</param>
    /// <param name="npgsqlDbType">The name of the <c>NpgsqlDbType</c> value.</param>
    public static void SetNpgsqlDbType(IDbDataParameter parameter, string npgsqlDbType)
    {
        var setter = NpgsqlDbTypeSetters.GetOrAdd(
            (parameter.GetType(), npgsqlDbType),
            key =>
            {
                var property = key.Item1.GetProperty("NpgsqlDbType", BindingFlags.Public | BindingFlags.Instance);
                if (property is null || !property.PropertyType.IsEnum)
                {
                    return null;
                }

                var value = Enum.Parse(property.PropertyType, key.Item2);
                return p => property.SetValue(p, value);
            }
        );

        setter?.Invoke(parameter);
    }

    private static string TypeName(IDbDataParameter parameter) => parameter.GetType().FullName ?? string.Empty;
}
