using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (statements, _, _) = await GetGrantStatementsAsync(
                db,
                schemaName,
                tableName,
                new DmPostgreSqlGrant(role, privileges),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
        return statements.Count > 0;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RevokeAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = new DmPostgreSqlGrant(role, privileges);
        var current = await GetPrivilegesAsync(db, schemaName, tableName, grant.Role, tx, cancellationToken).ConfigureAwait(false);
        if (!GetPrivilegeNames(privileges).Any(current.Privileges.Contains))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRevoke(schemaName, tableName, grant.Role, privileges),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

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
        var (sql, parameters) = SqlDoesFunctionExist(schemaName, functionName);
        if (
            await ExecuteScalarAsync<int>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false)
            > 0
        )
        {
            return false;
        }

        await ExecuteAsync(db, create, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreateSecurityInvokerViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);
        if (await DoesViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var version = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (version.Major < 15)
        {
            throw new NotSupportedException(
                $"PostgreSQL {version} has no security-invoker views: they need PostgreSQL 15. An ordinary view would use the "
                    + "permissions of its owner, to whom the policies do not apply."
            );
        }

        await ExecuteAsync(
                db,
                SqlCreateSecurityInvokerView(schemaName, viewName, definition),
                tx: tx,
                cancellationToken: cancellationToken
            )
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

    /// <summary>
    /// Creates the statements that give a role the permissions it is missing.
    /// </summary>
    /// <returns>The statements, what they give, and the permissions the role has on the table that are not in the grant.</returns>
    private async Task<(List<string> Statements, List<string> Missing, List<string> Extra)> GetGrantStatementsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlGrant grant,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var current = await GetPrivilegesAsync(db, schemaName, tableName, grant.Role, tx, cancellationToken).ConfigureAwait(false);
        var statements = new List<string>();
        var missing = new List<string>();
        var privileges = GetPrivilegeNames(grant.Privileges);

        var missingPrivileges = privileges.Except(current.Privileges).ToList();
        if (missingPrivileges.Count > 0)
        {
            statements.Add(SqlGrant(schemaName, tableName, grant.Role, grant.Privileges));
            missing.AddRange(missingPrivileges);
        }

        if (!current.UsesSchema)
        {
            statements.Add(SqlGrantSchemaUsage(schemaName, grant.Role));
            missing.Add("USAGE on the schema");
        }

        if (grant.Privileges.HasFlag(DmPostgreSqlTablePrivileges.Insert))
        {
            foreach (var sequence in current.ClosedSequences)
            {
                statements.Add(SqlGrantSequenceUsage(schemaName, sequence, grant.Role));
                missing.Add($"USAGE on sequence {sequence}");
            }
        }

        return (statements, missing, current.IsOwner ? [] : [.. current.Privileges.Except(privileges)]);
    }

    private async Task<(bool IsOwner, string[] Privileges, bool UsesSchema, string[] ClosedSequences)> GetPrivilegesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetPrivileges(schemaName, tableName, role);
        var rows = await QueryAsync<(bool is_owner, string[] privileges, bool uses_schema, string[] closed_sequences)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return rows.Count > 0 ? rows[0] : throw TableNotFound(schemaName, tableName);
    }

    private static List<string> GetPrivilegeNames(DmPostgreSqlTablePrivileges privileges) =>
        [
            .. new[]
            {
                DmPostgreSqlTablePrivileges.Select,
                DmPostgreSqlTablePrivileges.Insert,
                DmPostgreSqlTablePrivileges.Update,
                DmPostgreSqlTablePrivileges.Delete,
            }
                .Where(p => privileges.HasFlag(p))
                .Select(p => p.ToString().ToUpperInvariant()),
        ];
}
