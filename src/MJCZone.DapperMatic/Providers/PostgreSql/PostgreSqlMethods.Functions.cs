using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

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
    public override async Task<DmProviderFunction?> GetFunctionAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        var parenthesis = functionName.IndexOf('(', StringComparison.Ordinal);
        var name = parenthesis < 0 ? functionName : functionName[..parenthesis].Trim();
        List<DmPostgreSqlFunction> functions =
        [
            .. (await GetFunctionsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false))
                .Where(f => IsNameOf(f, name))
                .Cast<DmPostgreSqlFunction>(),
        ];
        if (parenthesis >= 0 && functions.Count > 0)
        {
            var (sql, parameters) = SqlGetFunctionId(functions[0], functionName[parenthesis..]);
            var id = await ExecuteScalarAsync<long?>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return functions.Find(f => f.StoredId == id);
        }

        return functions.Count > 1
            ? throw new ChangeRefusedException(
                $"There are {functions.Count} functions with the name '{name}'. Add the types of the parameters: "
                    + string.Join(" or ", functions.Select(f => $"{f.FunctionName}({f.StoredArguments})"))
                    + "."
            )
            : functions.FirstOrDefault();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Without those of an extension, those that DapperMatic wrote for a trigger or an enum, and those in C.
    /// </remarks>
    public override async Task<List<DmProviderFunction>> GetFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetFunctions(schemaName, functionNameFilter);
        return
        [
            .. (
                await QueryAsync<PostgreSqlFunctionRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false)
            ).Select(ReadFunction),
        ];
    }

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

    /// <inheritdoc/>
    /// <remarks>
    /// The types of the arguments are part of what identifies a function, so PostgreSQL is asked for those of the declared one: it is
    /// created as a temporary function, which only this connection sees.
    /// </remarks>
    protected override async Task<DmProviderFunction?> FindFunctionAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        var own = (DmPostgreSqlFunction)function;
        List<DmPostgreSqlFunction> functions =
        [
            .. (await GetFunctionsAsync(db, own.SchemaName, null, tx, cancellationToken).ConfigureAwait(false))
                .Where(f => IsNameOf(f, own.FunctionName))
                .Cast<DmPostgreSqlFunction>(),
        ];
        if (functions.Count == 0 || (functions.Count == 1 && functions[0].Parameters is null && own.Parameters is null))
        {
            return functions.FirstOrDefault();
        }

        var id = await InTransactionAsync(
                db,
                tx,
                async transaction =>
                {
                    var name = $"dm_{Guid.NewGuid():N}";
                    await ExecuteAsync(db, SqlCreateComparedFunction(name, own), tx: transaction, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    var (sql, parameters) = SqlFindSameFunction(name, functions[0]);
                    var found = await ExecuteScalarAsync<long?>(db, sql, parameters, tx: transaction, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteAsync(db, SqlDropComparedFunction(name), tx: transaction, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    return found;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return functions.Find(f => f.StoredId == id);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// PostgreSQL can replace a function while others use it, unless its result or the names of its parameters change. Then it is
    /// dropped and created again, with its permissions.
    /// </remarks>
    protected override async Task ChangeFunctionAsync(
        IDbConnection db,
        DmProviderFunction stored,
        DmProviderFunction function,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        var own = (DmPostgreSqlFunction)function.WithName(stored.SchemaName, stored.FunctionName);
        var refusal = await TryChangeAsync(
                db,
                () => ExecuteAsync(db, SqlWriteFunction("CREATE OR REPLACE", own), tx: tx, cancellationToken: cancellationToken),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        if (refusal is null)
        {
            return;
        }

        var (sql, parameters) = SqlGetFunctionPermissions((DmPostgreSqlFunction)stored);
        var permissions = await QueryAsync<(string? role_name, bool is_grantable)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var (othersSql, othersParameters) = SqlGetFunctionRestoreStatements((DmPostgreSqlFunction)stored);
        var others = await QueryAsync<string>(db, othersSql, othersParameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await InTransactionAsync(
                db,
                tx,
                async transaction =>
                {
                    await ExecuteAsync(db, SqlDropFunction(stored), tx: transaction, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteAsync(db, SqlCreateFunction(own), tx: transaction, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    var created = await FindFunctionAsync(db, own, transaction, cancellationToken).ConfigureAwait(false);
                    foreach (var statement in others)
                    {
                        await ExecuteAsync(db, statement, tx: transaction, cancellationToken: cancellationToken).ConfigureAwait(false);
                    }

                    foreach (var statement in SqlSetFunctionPermissions((DmPostgreSqlFunction)created!, permissions))
                    {
                        await ExecuteAsync(db, statement, tx: transaction, cancellationToken: cancellationToken).ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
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

    private static DmPostgreSqlFunction ReadFunction(PostgreSqlFunctionRow row) =>
        new(
            row.SchemaName,
            row.FunctionName,
            row.Returns,
            row.Body,
            row.Parameters,
            row.Language,
            row.Volatility switch
            {
                "i" => DmPostgreSqlFunctionVolatility.Immutable,
                "s" => DmPostgreSqlFunctionVolatility.Stable,
                _ => DmPostgreSqlFunctionVolatility.Volatile,
            },
            row.IsStrict,
            row.IsSecurityDefiner,
            row.Parallel switch
            {
                "s" => DmPostgreSqlFunctionParallel.Safe,
                "r" => DmPostgreSqlFunctionParallel.Restricted,
                _ => DmPostgreSqlFunctionParallel.Unsafe,
            },
            row.SearchPath
        )
        {
            StoredArguments = row.IdentityArguments,
            StoredId = row.Id,
            OtherFeatures = row.OtherFeatures,
        };
}
