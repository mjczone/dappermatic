using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    private const string ComparedDomain = "dm_domain_comparison";

    /// <inheritdoc/>
    public virtual async Task<bool> DoesDomainExistAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetDomainAsync(db, schemaName, domainName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetDomainNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? domainNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetDomainsAsync(db, schemaName, domainNameFilter, tx, cancellationToken).ConfigureAwait(false)
            ).Select(e => e.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlDomain?> GetDomainAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domainName);
        return FindByName(
            await GetDomainsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false),
            [domainName]
        );
    }

    /// <inheritdoc/>
    public virtual Task<List<DmPostgreSqlDomain>> GetDomainsAsync(
        IDbConnection db,
        string? schemaName,
        string? domainNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetDomains(schemaName, domainNameFilter);
        return ReadDomainsAsync(db, sql, parameters, tx, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateDomainIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlDomain domain,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(domain);
        return CreateTypeIfNotExistsAsync(
            db,
            own => DoesDomainExistAsync(db, domain.SchemaName, domain.Name, own, cancellationToken),
            async own =>
            {
                var based = await WithBaseTypeOfSchemaAsync(db, domain.SchemaName, domain, null, own, cancellationToken)
                    .ConfigureAwait(false);
                return [SqlCreateDomain(domain.SchemaName, based)];
            },
            tx,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateDomainIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        string dataType,
        string? check = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateDomainIfNotExistsAsync(
            db,
            new DmPostgreSqlDomain(domainName, dataType, check, schemaName),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual Task<bool> AlterDomainIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlDomain domain,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(domain);
        return InTransactionAsync(
            db,
            tx,
            async own =>
            {
                var stored = await FindDomainAsync(db, domain.SchemaName, domain, null, own, cancellationToken)
                    .ConfigureAwait(false);
                if (stored is null)
                {
                    return false;
                }

                var plan = new TypePlan(isAdditive: false, applyChanges: true);
                await PlanDomainAsync(db, domain.SchemaName, domain, plan, own, cancellationToken)
                    .ConfigureAwait(false);
                await plan.RequireNoDrift()
                    .ExecuteAsync(this, db, own, cancellationToken, throwOnRefusal: true)
                    .ConfigureAwait(false);
                return true;
            },
            cancellationToken: cancellationToken
        );
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameDomainIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        string newDomainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newDomainName);
        RequireSupportedName("domain", newDomainName);
        if (
            await GetDomainAsync(db, schemaName, domainName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameType(QualifyStoredName(stored.SchemaName!, stored.Name), newDomainName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropDomainIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetDomainAsync(db, schemaName, domainName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlDropDomain(QualifyStoredName(stored.SchemaName!, stored.Name)),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    private async Task<List<DmPostgreSqlDomain>> ReadDomainsAsync(
        IDbConnection db,
        string sql,
        object? parameters,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var rows = await QueryAsync<(
            string schema_name,
            string domain_name,
            string data_type,
            bool is_nullable,
            string? default_expression,
            string? collation_name,
            string[]? check_names,
            string[]? check_definitions
        )>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return
        [
            .. rows.Select(r =>
            {
                // CHECK ((VALUE ~~ '%@%'::text)), perhaps with NOT VALID after it
                var checks = (r.check_definitions ?? [])
                    .Select(d => d.EndsWith(" NOT VALID", StringComparison.Ordinal) ? d[..^10] : d)
                    .Select(d => SqlExpressionText.StripParentheses(d["CHECK ".Length..]))
                    .ToList();
                return new DmPostgreSqlDomain(
                    r.domain_name,
                    r.data_type,
                    checks.Count > 1 ? string.Join(" AND ", checks.Select(c => $"({c})")) : checks.FirstOrDefault(),
                    r.schema_name,
                    r.default_expression,
                    r.is_nullable,
                    r.collation_name
                )
                {
                    CheckNames = r.check_names ?? [],
                };
            }),
        ];
    }

    private async Task<DmPostgreSqlDomain?> FindDomainAsync(
        IDbConnection db,
        string? schemaName,
        DmPostgreSqlDomain declared,
        TypePlan? plan,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        FindByName(
            await GetDomainsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false),
            GetPossibleNames(schemaName, declared.Name, declared.PreviousNames, plan)
        );

    /// <summary>
    /// Writes the type that a domain is based on with the schema of the domain, when that schema has it.
    /// </summary>
    private async Task<DmPostgreSqlDomain> WithBaseTypeOfSchemaAsync(
        IDbConnection db,
        string? schemaName,
        DmPostgreSqlDomain domain,
        TypePlan? plan,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var type = await FindTypeOfSchemaAsync(db, schemaName, domain.DataType, tx, cancellationToken, plan)
            .ConfigureAwait(false);
        return type is null
            ? domain
            : new DmPostgreSqlDomain(
                domain.Name,
                type,
                domain.Check,
                domain.SchemaName,
                domain.DefaultExpression,
                domain.IsNullable,
                domain.Collation,
                domain.PreviousNames
            );
    }

    /// <summary>
    /// Compares a declared domain with the database, and adds what follows to the plan.
    /// </summary>
    private async Task PlanDomainAsync(
        IDbConnection db,
        string? schemaName,
        DmPostgreSqlDomain declared,
        TypePlan plan,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var stored = await FindDomainAsync(db, schemaName, declared, plan, tx, cancellationToken).ConfigureAwait(false);
        if (plan.IsAdditive && stored is not null)
        {
            if (!IsNameOf(stored.Name, declared.Name))
            {
                plan.PostponedNames.Add(declared.Name);
            }

            return;
        }

        if (stored is null && plan.PostponedNames.Exists(n => IsNameOf(GetSimpleTypeName(declared.DataType), n)))
        {
            plan.PostponedNames.Add(declared.Name);
            return;
        }

        var based = await WithBaseTypeOfSchemaAsync(db, schemaName, declared, plan, tx, cancellationToken)
            .ConfigureAwait(false);
        if (stored is null)
        {
            plan.Add(declared, DmProviderElementChangeType.Created);
            plan.Statements.Add(SqlCreateDomain(schemaName, based));
            plan.NewNames.Add(GetStoredTypeName(schemaName, declared.Name));
            return;
        }

        var (rewritten, refusal) = await RewriteDomainAsync(db, stored.SchemaName!, based, tx, cancellationToken)
            .ConfigureAwait(false);
        if (rewritten is null)
        {
            plan.AddDrift(
                declared.Name,
                Describe(declared),
                Describe(stored),
                $"The domain '{declared.Name}' was not compared, because PostgreSQL refuses to rewrite it: {refusal}"
            );
        }
        else if (rewritten.DataType != stored.DataType || rewritten.Collation != stored.Collation)
        {
            plan.AddDrift(
                declared.Name,
                Describe(rewritten),
                Describe(stored),
                $"The domain '{declared.Name}' has another type or collation, and PostgreSQL cannot change that."
            );
        }

        if (rewritten is not null)
        {
            List<string> differences =
            [
                .. rewritten.Check == stored.Check ? Array.Empty<string>() : ["check"],
                .. rewritten.DefaultExpression == stored.DefaultExpression ? Array.Empty<string>() : ["default"],
                .. rewritten.IsNullable == stored.IsNullable ? Array.Empty<string>() : ["NOT NULL"],
            ];
            if (differences.Count > 0 && plan.ApplyChanges)
            {
                plan.Add(declared, DmProviderElementChangeType.Changed, string.Join(", ", differences));
                plan.Attempts.Add(
                    (
                        plan.Changes[^1],
                        [
                            .. SqlAlterDomain(
                                QualifyStoredName(stored.SchemaName!, stored.Name),
                                stored,
                                declared,
                                rewritten.Check != stored.Check,
                                rewritten.DefaultExpression != stored.DefaultExpression
                            ),
                        ]
                    )
                );
            }
            else if (differences.Count > 0)
            {
                plan.AddDrift(
                    declared.Name,
                    Describe(rewritten),
                    Describe(stored),
                    $"The domain '{declared.Name}' differs: {string.Join(", ", differences)}."
                );
            }
        }

        if (!IsNameOf(stored.Name, declared.Name))
        {
            RequireSupportedName("domain", declared.Name);
            plan.Add(declared, DmProviderElementChangeType.Renamed, $"was '{stored.Name}'");
            plan.Statements.Add(SqlRenameType(QualifyStoredName(stored.SchemaName!, stored.Name), declared.Name));
            plan.NewNames.Add(GetStoredTypeName(schemaName, declared.Name));
        }
    }

    /// <summary>
    /// Lets PostgreSQL write a declared domain in its own words, as a temporary one that is rolled back.
    /// </summary>
    private async Task<(DmPostgreSqlDomain? Domain, string? Refusal)> RewriteDomainAsync(
        IDbConnection db,
        string schemaName,
        DmPostgreSqlDomain declared,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        const string savepoint = "dm_compare_domain";
        var create = SqlCreateDomainForComparison(declared);
        DmPostgreSqlDomain? rewritten = null;
        string? refusal = null;
        await ExecuteAsync(db, $"SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await ExecuteAsync(db, create, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
            var (sql, parameters) = SqlGetComparedDomain(schemaName);
            rewritten = (
                await ReadDomainsAsync(db, sql, parameters, tx, cancellationToken).ConfigureAwait(false)
            ).Single();
        }
        catch (DbException ex) when (!DmDatabaseErrors.IsDeadlock(ex))
        {
            refusal = ex.Message;
        }

        await ExecuteAsync(db, $"ROLLBACK TO SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await ExecuteAsync(db, $"RELEASE SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return (rewritten, refusal);
    }

    private static string Describe(DmPostgreSqlDomain domain) =>
        domain.DataType
        + (domain.Collation is null ? string.Empty : $" COLLATE {domain.Collation}")
        + (domain.DefaultExpression is null ? string.Empty : $" DEFAULT {domain.DefaultExpression}")
        + (domain.IsNullable ? string.Empty : " NOT NULL")
        + (domain.Check is null ? string.Empty : $" CHECK ({domain.Check})");
}
