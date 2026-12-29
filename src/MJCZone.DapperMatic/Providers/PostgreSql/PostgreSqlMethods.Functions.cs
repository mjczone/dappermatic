using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesSessionValueFunctionExistAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetSessionValueFunctionAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlSessionValueFunction?> GetSessionValueFunctionAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        var functions = await GetSessionValueFunctionsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false);
        return functions.Find(f => f.FunctionName.Equals(NormalizeName(functionName), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlSessionValueFunction>> GetSessionValueFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetSessionValueFunctions(schemaName, functionNameFilter);
        var rows = await QueryAsync<(string function_name, string session_value_name, string sql_type)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return
        [
            .. rows.Select(r => new DmPostgreSqlSessionValueFunction(
                NormalizeSchemaName(schemaName),
                r.function_name,
                r.session_value_name,
                r.sql_type
            )),
        ];
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetSessionValueFunctionNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetSessionValueFunctionsAsync(db, schemaName, functionNameFilter, tx, cancellationToken).ConfigureAwait(false)
            ).Select(f => f.FunctionName),
        ];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        string sessionValueName,
        Type valueType,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        ArgumentNullException.ThrowIfNull(sessionValueName);
        ArgumentNullException.ThrowIfNull(valueType);

        var create = SqlCreateSessionValueFunction(schemaName, functionName, sessionValueName, valueType);
        if (await DoesSessionValueFunctionExistAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, create, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameSessionValueFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newFunctionName);
        if (!await DoesSessionValueFunctionExistAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameFunction(schemaName, functionName, newFunctionName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropSessionValueFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesSessionValueFunctionExistAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropFunction(schemaName, functionName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Gets the PostgreSQL type of a session value.
    /// </summary>
    /// <param name="valueType">The .NET type.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentException">The type is not supported.</exception>
    protected virtual string GetSessionValueSqlType(Type valueType)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        if (valueType.IsArray)
        {
            return $"{GetSessionValueSqlType(valueType.GetElementType()!)}[]";
        }

        var type = Nullable.GetUnderlyingType(valueType) ?? valueType;
        return type switch
        {
            _ when type == typeof(Guid) => "uuid",
            _ when type == typeof(string) => "text",
            _ when type == typeof(short) => "smallint",
            _ when type == typeof(int) => "integer",
            _ when type == typeof(long) => "bigint",
            _ when type == typeof(decimal) => "numeric",
            _ when type == typeof(bool) => "boolean",
            _ when type == typeof(DateOnly) => "date",
            _ => throw new ArgumentException(
                $"A session value cannot be a {valueType}. Use Guid, string, short, int, long, decimal, bool or DateOnly, or an array of one.",
                nameof(valueType)
            ),
        };
    }
}
