using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    private static readonly Dictionary<Type, string> _sessionValueSqlTypes = new()
    {
        [typeof(Guid)] = "char(36)",
        [typeof(string)] = "varchar(4000)",
        [typeof(short)] = "smallint",
        [typeof(int)] = "int",
        [typeof(long)] = "bigint",
        [typeof(decimal)] = "decimal(38,10)",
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
    public virtual async Task<DmMySqlSessionValueFunction?> GetSessionValueFunctionAsync(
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
    public virtual async Task<List<DmMySqlSessionValueFunction>> GetSessionValueFunctionsAsync(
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
            .. rows.Select(r => new DmMySqlSessionValueFunction(
                null,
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
        var function = new DmMySqlSessionValueFunction(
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
        DmMySqlSessionValueFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentException.ThrowIfNullOrWhiteSpace(function.FunctionName);
        if (!_sessionValueSqlTypes.ContainsValue(function.SqlType))
        {
            throw new ArgumentException(
                $"A session value cannot be a {function.SqlType}. Use {string.Join(", ", _sessionValueSqlTypes.Values)}.",
                nameof(function)
            );
        }

        // MySQL 5.7 does not compare the text of a function with a column that has another collation. Later versions do, and
        // there the collation would keep the function from being compared with a literal.
        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        var create = SqlCreateSessionValueFunction(
            function.SchemaName,
            function.FunctionName,
            function.SessionValueName,
            function.SqlType,
            usesTableCollation: !server.HasRoles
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
        if (
            await GetSessionValueFunctionAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false)
            is not { } function
        )
        {
            return false;
        }

        // The database cannot rename a function
        var renamed = new DmMySqlSessionValueFunction(null, newFunctionName, function.SessionValueName, function.SqlType);
        if (!await CreateSessionValueFunctionIfNotExistsAsync(db, renamed, tx, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException($"A function named '{newFunctionName}' exists already.");
        }

        await ExecuteAsync(db, SqlDropFunction(schemaName, functionName), tx: tx, cancellationToken: cancellationToken)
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
    /// Gets the MySQL type of a session value.
    /// </summary>
    /// <param name="valueType">The .NET type.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentException">The type is not supported.</exception>
    protected virtual string GetSessionValueSqlType(Type valueType)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        var type = Nullable.GetUnderlyingType(valueType) ?? valueType;
        return _sessionValueSqlTypes.TryGetValue(type, out var sqlType)
            ? sqlType
            : throw new ArgumentException(
                $"A session value cannot be a {valueType}. Use Guid, string, short, int, long, decimal or DateOnly.",
                nameof(valueType)
            );
    }
}
