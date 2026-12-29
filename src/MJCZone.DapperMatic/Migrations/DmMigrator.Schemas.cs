using System.Data;
using System.Reflection;
using MJCZone.DapperMatic.Migrations.Internal;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// Migrating several schemas: a schema per tenant, with the shared models in one schema.
/// </summary>
public sealed partial class DmMigrator
{
    private static readonly MethodInfo ShallowCopy = typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>
    /// Migrates the registered models into several schemas: the models <see cref="DmSchemaLayout"/> declares shared
    /// once, into the shared schema, and every other model into each schema listed.
    /// </summary>
    /// <param name="connectionFactory">Makes a connection for a schema's run, which the run opens and disposes.</param>
    /// <param name="schemas">
    /// The schemas, such as every tenant's from a registry; the shared schema may be one of them, for the tenant that
    /// shares it. A schema that does not exist is created.
    /// </param>
    /// <param name="maxParallelism">The most schemas migrated at once, after the shared schema.</param>
    /// <param name="force">True to reconcile every table whatever was recorded, as for <see cref="MigrateAsync"/>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Each schema's outcome. A schema that fails does not stop the others; nothing of its run is recorded.</returns>
    /// <exception cref="NotSupportedException">The provider has no schemas.</exception>
    /// <exception cref="InvalidOperationException">A model migrated into every schema has a foreign key to a shared one.</exception>
    /// <remarks>
    /// Each schema has its own ledger, lock and transaction: the shared schema's ledger records the shared models and,
    /// when it is listed, its tenant's. The shared schema is migrated first, then the others in parallel.
    /// </remarks>
    public async Task<DmSchemaMigrationResult> MigrateSchemasAsync(
        Func<IDbConnection> connectionFactory,
        IEnumerable<string> schemas,
        int maxParallelism = 4,
        bool force = false,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        RefuseHooksForUnregisteredModels();
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxParallelism, 1);
        List<string> listed = [.. schemas.Distinct(StringComparer.OrdinalIgnoreCase)];
        if (listed.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("A schema's name is empty.", nameof(schemas));
        }

        string defaultSchema;
        using (var probe = connectionFactory())
        {
            if (!probe.SupportsSchemas())
            {
                throw new NotSupportedException($"{probe.GetDbProviderType()} has no schemas to migrate: use MigrateAsync.");
            }

            defaultSchema = TableStateLedger.GetTableKey(probe, null, "t").Split('.')[0];
        }

        var sharedTables = new HashSet<DmTable>(DmSchemaLayout.SharedModels.Select(DmTableFactory.GetTable), ReferenceEqualityComparer.Instance);
        var shared = _tables.Where(t => sharedTables.Contains(t) || sharedTables.Any(s => Same(s.TableName, t.TableName))).ToList();
        var perSchema = _tables.Except(shared).ToList();
        List<DmTable> allShared = [.. shared.Union(sharedTables)];

        var sharedSchema = DmSchemaLayout.SharedSchemaName;
        if (_drops.FirstOrDefault(d => d.SchemaName is not null && !listed.Append(sharedSchema).Any(s => Same(s, d.SchemaName))) is { TableName: not null } stray)
        {
            throw new InvalidOperationException(
                $"Table '{stray.TableName}' is declared as dropped from schema '{stray.SchemaName}', which is not being migrated."
            );
        }

        var sharedListed = sharedSchema is not null && listed.Contains(sharedSchema, StringComparer.OrdinalIgnoreCase);
        var outcomes = new List<DmSchemaMigrationOutcome>();
        if (shared.Count > 0 || sharedListed || _drops.Any(d => sharedSchema is not null && Same(d.SchemaName, sharedSchema)))
        {
            List<(DmTable Copy, DmTable Model)> tables =
            [
                .. shared.Select(t => (sharedSchema is null ? t : InSchema(t, sharedSchema, SchemaOf), t)),
                .. sharedListed ? perSchema.Select(t => (InSchema(t, sharedSchema!, SchemaOf), t)) : [],
            ];
            outcomes.Add(await RunSchemaAsync(sharedSchema ?? Options.SchemaName, tables, isShared: true, cancellationToken).ConfigureAwait(false));
        }

        var others = listed.Where(s => !sharedListed || !Same(s, sharedSchema!)).ToList();
        var results = new DmSchemaMigrationOutcome[others.Count];
        await Parallel
            .ForEachAsync(
                Enumerable.Range(0, others.Count),
                new ParallelOptions { MaxDegreeOfParallelism = maxParallelism, CancellationToken = cancellationToken },
                async (i, token) =>
                    results[i] = await RunSchemaAsync(others[i], [.. perSchema.Select(t => (InSchema(t, others[i], SchemaOf), t))], isShared: false, token)
                        .ConfigureAwait(false)
            )
            .ConfigureAwait(false);
        outcomes.AddRange(results);
        return new DmSchemaMigrationResult { Schemas = outcomes };

        // The schema of a table that a foreign key of a model copied into a schema references, or null for that same schema.
        string? SchemaOf(string schema, string? referencedSchema, string? referencedTable)
        {
            string OrDefault(string? name) => string.IsNullOrWhiteSpace(name) ? defaultSchema : name;
            bool Is(DmTable t) =>
                Same(t.TableName, referencedTable) && (referencedSchema is null || Same(OrDefault(t.SchemaName), OrDefault(referencedSchema)));

            var found =
                allShared.FirstOrDefault(Is) is { } target ? sharedSchema ?? target.SchemaName ?? string.Empty
                : perSchema.Any(Is) ? null
                : referencedSchema;
            return Same(found, schema) ? null : found;
        }

        async Task<DmSchemaMigrationOutcome> RunSchemaAsync(string? schema, List<(DmTable Copy, DmTable Model)> tables, bool isShared, CancellationToken token)
        {
            try
            {
                using var db = connectionFactory();
                var migrator = new DmMigrator(Options.ForSchema(schema)) { _runsAtOnce = maxParallelism };
                migrator._hooks.AddRange(_hooks);

                // A drop that names no schema is for the listed schemas; the shared one may hold the table now.
                var isListed = schema is not null && listed.Contains(schema, StringComparer.OrdinalIgnoreCase);
                migrator._drops.AddRange(
                    _drops
                        .Where(d => d.SchemaName is null ? isListed && !(isShared && shared.Any(t => Same(t.TableName, d.TableName))) : Same(d.SchemaName, schema))
                        .Select(d => (schema, d.TableName))
                );
                foreach (var (copy, model) in tables)
                {
                    var origin = _origins[model];
                    migrator.Register(copy, origin.ModelType, origin.Source);
                }

                var result = await migrator.RunAsync(db, force, token).ConfigureAwait(false);
                return new DmSchemaMigrationOutcome { SchemaName = schema, IsShared = isShared, Result = result };
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                return new DmSchemaMigrationOutcome { SchemaName = schema, IsShared = isShared, Exception = exception };
            }
        }
    }

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // A copy of a model in another schema, its parts too; the model is cached by DmTableFactory and left as it is.
    private static DmTable InSchema(DmTable table, string schemaName, Func<string, string?, string?, string?> schemaOf)
    {
        T Copy<T>(T item)
            where T : class => (T)ShallowCopy.Invoke(item, null)!;

        T InIt<T>(T item, Action<T> set)
            where T : class
        {
            var copy = Copy(item);
            set(copy);
            return copy;
        }

        var copy = Copy(table);
        copy.SchemaName = schemaName;
        copy.Columns = [.. table.Columns.Select(c => InIt(
                c.Copy(),
                x =>
                {
                    x.SchemaName = schemaName;
                    x.ReferencedSchemaName = c.IsForeignKey ? schemaOf(schemaName, c.ReferencedSchemaName, c.ReferencedTableName) : null;
                }
            ))];
        copy.PrimaryKeyConstraint = table.PrimaryKeyConstraint is { } key ? InIt(key, x => x.SchemaName = schemaName) : null;
        copy.CheckConstraints = [.. table.CheckConstraints.Select(c => InIt(c, x => x.SchemaName = schemaName))];
        copy.DefaultConstraints = [.. table.DefaultConstraints.Select(c => InIt(c, x => x.SchemaName = schemaName))];
        copy.UniqueConstraints = [.. table.UniqueConstraints.Select(c => InIt(c, x => x.SchemaName = schemaName))];
        copy.ForeignKeyConstraints = [.. table.ForeignKeyConstraints.Select(c => InIt(
                c,
                x =>
                {
                    x.SchemaName = schemaName;
                    x.ReferencedSchemaName = schemaOf(schemaName, c.ReferencedSchemaName, c.ReferencedTableName);
                }
            ))];
        copy.Indexes = [.. table.Indexes.Select(c => InIt(c, x => x.SchemaName = schemaName))];
        return copy;
    }
}
