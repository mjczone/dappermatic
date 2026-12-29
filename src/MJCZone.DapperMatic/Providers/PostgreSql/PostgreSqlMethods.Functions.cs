using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    private static readonly Dictionary<Type, string> _sessionValueSqlTypes = new()
    {
        [typeof(Guid)] = "uuid",
        [typeof(string)] = "text",
        [typeof(short)] = "smallint",
        [typeof(int)] = "integer",
        [typeof(long)] = "bigint",
        [typeof(decimal)] = "numeric",
        [typeof(bool)] = "boolean",
        [typeof(DateOnly)] = "date",
    };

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
        var function = new DmPostgreSqlSessionValueFunction(
            schemaName,
            functionName,
            sessionValueName,
            GetSessionValueSqlType(valueType)
        );
        return await CreateSessionValueFunctionIfNotExistsAsync(db, function, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlSessionValueFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentException.ThrowIfNullOrWhiteSpace(function.FunctionName);
        var elementType = function.SqlType.EndsWith("[]", StringComparison.Ordinal) ? function.SqlType[..^2] : function.SqlType;
        if (!_sessionValueSqlTypes.ContainsValue(elementType))
        {
            throw new ArgumentException(
                $"A session value cannot be a {function.SqlType}. Use {string.Join(", ", _sessionValueSqlTypes.Values)}, or an array of one.",
                nameof(function)
            );
        }

        var create = SqlCreateSessionValueFunction(
            function.SchemaName,
            function.FunctionName,
            function.SessionValueName,
            function.SqlType
        );

        // Any function with this name stands in the way, also one that does something else
        var (sql, parameters) = SqlDoesFunctionExist(function.SchemaName, function.FunctionName);
        if (
            await ExecuteScalarAsync<int>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) > 0
        )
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
        RequireSupportedName("function", newFunctionName);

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
        return _sessionValueSqlTypes.TryGetValue(type, out var sqlType)
            ? sqlType
            : throw new ArgumentException(
                $"A session value cannot be a {valueType}. Use Guid, string, short, int, long, decimal, bool or DateOnly, or an array of one.",
                nameof(valueType)
            );
    }
}
