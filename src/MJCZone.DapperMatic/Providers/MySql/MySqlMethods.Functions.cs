using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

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
    public override async Task<List<DmProviderFunction>> GetFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetFunctionNames(functionNameFilter);
        var names = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var functions = new List<DmProviderFunction>();
        foreach (var name in names)
        {
            var (_, sqlMode, statement) = (
                await QueryAsync<(string Name, string SqlMode, string? Statement)>(
                        db,
                        SqlShowCreateFunction(name),
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false)
            ).Single();
            functions.Add(ReadFunction(name, statement, sqlMode));
        }

        return functions;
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

        var permissions = await GetFunctionPermissionsAsync(db, function.FunctionName, tx, cancellationToken).ConfigureAwait(false);
        await GrantOnNewFunctionAsync(db, NormalizeName(newFunctionName), permissions, tx).ConfigureAwait(false);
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

    /// <inheritdoc/>
    /// <remarks>
    /// MySQL cannot change a function, and cannot undo a drop. The new one is created under another name first, so that the old one
    /// stays when MySQL refuses it.
    /// </remarks>
    protected override async Task ChangeFunctionAsync(
        IDbConnection db,
        DmProviderFunction stored,
        DmProviderFunction function,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        var own = ((DmMySqlFunction)function).OwnedBy((DmMySqlFunction)stored);
        var permissions = (await GetFunctionPermissionsAsync(db, stored.FunctionName, tx, cancellationToken).ConfigureAwait(false))
            .Where(p => !p.StaysAfterDrop)
            .ToList();
        await TryFunctionAsync(db, own, permissions, tx, cancellationToken).ConfigureAwait(false);
        await base.ChangeFunctionAsync(db, stored, own, tx, cancellationToken).ConfigureAwait(false);
        await GrantOnFunctionAsync(db, NormalizeName(own.FunctionName), permissions, tx).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override Task RenameStoredFunctionAsync(
        IDbConnection db,
        DmProviderFunction stored,
        string newFunctionName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        InSqlModeAsync(
            db,
            (stored as DmMySqlFunction)?.StoredSqlMode,
            async () =>
            {
                // The new one is there before the old one goes
                var statements = SqlRenameFunction(stored, newFunctionName);
                var permissions = await GetFunctionPermissionsAsync(db, stored.FunctionName, tx, cancellationToken).ConfigureAwait(false);
                await ExecuteAsync(db, statements[0], tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
                await GrantOnNewFunctionAsync(db, NormalizeName(newFunctionName), permissions, tx).ConfigureAwait(false);
                await ExecuteTogetherAsync(db, [.. statements.Skip(1)], tx, cancellationToken).ConfigureAwait(false);
                return true;
            },
            tx,
            cancellationToken
        );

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

    private static DmMySqlFunction ReadFunction(string name, string? statement, string sqlMode)
    {
        if (statement is null)
        {
            return DmMySqlFunction.Unreadable(null, name, "its text, which this user cannot see");
        }

        // CREATE [DEFINER=...] [AGGREGATE] FUNCTION name(parameters) RETURNS type, then each option on a line of its own, then the body
        var tokens = SqlFunctionText.Tokenize(statement, hasBackslashes: true);
        var function = SqlFunctionText.FindWord(tokens, 0, "FUNCTION");
        var open = function + 2;
        var close = SqlFunctionText.FindClosing(tokens, open);
        var returns = tokens[close + 2].Index;
        var line = statement.IndexOf('\n', tokens[close + 2].Index + tokens[close + 2].Length);
        var options = FunctionOptionsRegex().Match(statement, line);
        var comment = FunctionCommentRegex().Match(options.Value);
        bool Has(string option) => FunctionLineRegex().Matches(options.Value).Any(m => m.Groups[1].Value == option);
        return new DmMySqlFunction(
            null,
            name,
            statement[returns..line],
            statement[(options.Index + options.Length)..],
            statement[(tokens[open].Index + 1)..tokens[close].Index],
            Has("DETERMINISTIC"),
            Has("NO SQL") ? DmMySqlFunctionDataAccess.NoSql
                : Has("READS SQL DATA") ? DmMySqlFunctionDataAccess.ReadsSqlData
                : Has("MODIFIES SQL DATA") ? DmMySqlFunctionDataAccess.ModifiesSqlData
                : DmMySqlFunctionDataAccess.ContainsSql,
            Has("SQL SECURITY INVOKER"),
            comment.Success ? comment.Groups[1].Value
                    .Replace("''", "'", StringComparison.Ordinal)
                    .Replace(@"\\", "\\", StringComparison.Ordinal)
                : null
        )
        {
            StoredDefiner = ReadDefiner(statement),
            StoredSqlMode = sqlMode,
            OtherFeatures = tokens[function - 1].Value.Equals("AGGREGATE", StringComparison.OrdinalIgnoreCase) ? "AGGREGATE" : null,
        };
    }

    // Each option is on a line of its own, after four spaces
    [GeneratedRegex(
        @"\G\n(?:    (?:DETERMINISTIC|NO SQL|READS SQL DATA|MODIFIES SQL DATA|SQL SECURITY INVOKER|COMMENT '(?:[^'\\]|''|\\.)*')\n)*",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex FunctionOptionsRegex();

    [GeneratedRegex(@"^    ([A-Z ]+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex FunctionLineRegex();

    [GeneratedRegex(@"\n    COMMENT '((?:[^'\\]|''|\\.)*)'\n", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex FunctionCommentRegex();

    // One statement needs no block
    [GeneratedRegex(@"^(?:BEGIN|RETURN)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FunctionBlockRegex();

    /// <summary>
    /// Creates a function under a name that nothing uses, with its permissions, and drops it.
    /// </summary>
    private async Task TryFunctionAsync(
        IDbConnection db,
        DmProviderFunction function,
        IReadOnlyList<MySqlFunctionPermission> permissions,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var trial = function.WithName(function.SchemaName, $"dm_{Guid.NewGuid():N}");
        await ExecuteAsync(db, SqlCreateFunction(trial), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        await GrantOnNewFunctionAsync(db, trial.FunctionName, permissions, tx).ConfigureAwait(false);
        await ExecuteAsync(db, SqlDropFunction(trial), tx: tx, cancellationToken: CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads which accounts have permissions on a function. A user who cannot read them gets none: most applications cannot, and
    /// must still be able to change their own functions.
    /// </summary>
    private async Task<IReadOnlyList<MySqlFunctionPermission>> GetFunctionPermissionsAsync(
        IDbConnection db,
        string functionName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetFunctionPermissions(functionName);
        try
        {
            var permissions = await QueryAsync<MySqlFunctionPermission>(
                    db,
                    sql,
                    parameters,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            return [.. permissions.Where(p => p.StaysAfterDrop || !p.IsAutomatic)];
        }
        catch (DbException ex)
            when (DmDatabaseErrors.Classify(ex) is DmDatabaseErrorKind.PermissionDenied or DmDatabaseErrorKind.ObjectNotFound)
        {
            return [];
        }
    }

    /// <summary>
    /// Gives accounts their permissions on a function that was just created, or drops it when the user may not give them.
    /// </summary>
    private async Task GrantOnNewFunctionAsync(
        IDbConnection db,
        string functionName,
        IReadOnlyList<MySqlFunctionPermission> permissions,
        IDbTransaction? tx
    )
    {
        try
        {
            await GrantOnFunctionAsync(db, functionName, permissions, tx).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await ExecuteAsync(db, SqlDropFunction(null, functionName), tx: tx, cancellationToken: CancellationToken.None)
                .ConfigureAwait(false);
            throw new ChangeRefusedException(
                $"The function was not changed, because others have permissions on it that this user cannot give again: {ex.Message}"
            );
        }
    }

    /// <summary>
    /// Gives accounts their permissions on a function. This cannot be cancelled, because they would be lost.
    /// </summary>
    private async Task GrantOnFunctionAsync(
        IDbConnection db,
        string functionName,
        IReadOnlyList<MySqlFunctionPermission> permissions,
        IDbTransaction? tx
    )
    {
        foreach (var permission in permissions)
        {
            await ExecuteAsync(
                    db,
                    SqlGrantFunction(functionName, permission.User, permission.Host, permission.Privileges),
                    tx: tx,
                    cancellationToken: CancellationToken.None
                )
                .ConfigureAwait(false);
        }
    }
}
