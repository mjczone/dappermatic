using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public override async Task<List<DmProviderTrigger>> GetTriggersAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetTriggers(schemaName, tableName, triggerNameFilter);
        var rows = await QueryAsync<PostgreSqlTriggerRow>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => ReadTrigger(schemaName, r))];
    }

    /// <inheritdoc/>
    /// <remarks>The functions that DapperMatic created for the triggers of the table go with it.</remarks>
    public override async Task<bool> DropTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var functions = await GetOwnTriggerFunctionsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
        if (functions.Count == 0)
        {
            return await base.DropTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        }

        return await InTransactionAsync(
                db,
                tx,
                async transaction =>
                {
                    var dropped = await base.DropTableIfExistsAsync(db, schemaName, tableName, transaction, cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteTogetherAsync(db, functions, transaction, cancellationToken).ConfigureAwait(false);
                    return dropped;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// PostgreSQL rewrites the condition, so the trigger is also created on an empty temporary table, and the two rewritten texts are
    /// compared.
    /// </remarks>
    protected override async Task<string?> CompareTriggerAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        DmProviderTrigger declared,
        DmProviderTrigger stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        var (own, existing) = ((DmPostgreSqlTrigger)declared, (DmPostgreSqlTrigger)stored);
        var function = own.Function is null ? null : DescribeTriggerFunction(table.SchemaName, own.Function);
        var when = own.When;
        if (when is not null && existing.When is not null && when != existing.When)
        {
            when = await RewriteTriggerConditionAsync(db, table, existingTableName, own, existing, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        // The order of the columns means nothing
        IReadOnlyList<string> columns = [.. own.UpdateOf.Select(NormalizeName)];
        if (columns.ToHashSet().SetEquals(existing.UpdateOf))
        {
            columns = existing.UpdateOf;
        }

        return await base.CompareTriggerAsync(
                db,
                table,
                existingTableName,
                own.AsStored(function, when, columns, NormalizeTableName(own.OldTable), NormalizeTableName(own.NewTable)),
                stored,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the name of the function that DapperMatic creates for a trigger.
    /// </summary>
    /// <param name="tableName">The table.</param>
    /// <param name="triggerName">The trigger, whose name is only unique for the table.</param>
    /// <returns>The name, which PostgreSQL does not have to cut off.</returns>
    protected string GetTriggerFunctionName(string tableName, string triggerName)
    {
        var name = $"{NormalizeName(tableName)}__{NormalizeName(triggerName)}";
        return name.Length <= 63
            ? name
            : $"{name[..54]}_{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..8]}";
    }

    /// <summary>
    /// Creates the statements that drop the functions DapperMatic created for the triggers of a table.
    /// </summary>
    private async Task<List<string>> GetOwnTriggerFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        [
            .. (await GetTriggersAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false))
                .OfType<DmPostgreSqlTrigger>()
                .Select(t => t.StoredFunction!)
                .Where(f => f.IsOwn)
                .Select(f => SqlDropTriggerFunction(f.SchemaName, f.FunctionName)),
        ];

    /// <summary>
    /// Renames the functions of triggers whose table was renamed, so that another table can have the old name.
    /// </summary>
    private async Task<List<string>> GetTriggerFunctionRenamesAsync(
        IDbConnection db,
        DmTable table,
        IEnumerable<string> changedTriggers,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (table.PreviousNames.Count == 0)
        {
            return [];
        }

        // A renamed trigger is still read under its earlier name, and its function is renamed with it
        var changed = changedTriggers.Select(NormalizeName).ToHashSet();
        changed.UnionWith(
            table
                .ProviderElements.OfType<DmPostgreSqlTrigger>()
                .Where(t => changed.Contains(NormalizeName(t.Name)))
                .SelectMany(t => t.PreviousNames)
                .Select(NormalizeName)
                .ToList()
        );
        return
        [
            .. (await GetTriggersAsync(db, table.SchemaName, table.TableName, null, tx, cancellationToken).ConfigureAwait(false))
                .OfType<DmPostgreSqlTrigger>()
                .Where(t => t.StoredFunction!.IsOwn && !changed.Contains(NormalizeName(t.Name)))
                .Select(t => (Function: t.StoredFunction!, NewName: GetTriggerFunctionName(table.TableName, t.Name)))
                .Where(f => f.Function.FunctionName != f.NewName)
                .SelectMany(f => SqlRenameTriggerFunction(f.Function.SchemaName, f.Function.FunctionName, f.NewName)),
        ];
    }

    private async Task<string> RewriteTriggerConditionAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        DmPostgreSqlTrigger declared,
        DmPostgreSqlTrigger stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        const string savepoint = "dm_compare_trigger";
        var when = declared.When!;
        await ExecuteAsync(db, $"SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await ExecuteAsync(
                    db,
                    SqlCreateComparisonTable(table.SchemaName, existingTableName, table.TableName),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);

            // The condition can name the schema of the table, which is not that of the temporary one
            var compared = declared.AsStored(
                null,
                ReplaceSchemaPlaceholder(table.SchemaName, when),
                declared.UpdateOf,
                declared.OldTable,
                declared.NewTable
            );
            var function = stored.StoredFunction!;
            await ExecuteAsync(
                    db,
                    SqlCreateTrigger(
                        TemporarySchema,
                        table.TableName,
                        compared,
                        $"{QuoteStoredName(function.SchemaName)}.{QuoteStoredName(function.FunctionName)}"
                    ),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            var definition = await ExecuteScalarAsync<string>(
                    db,
                    SqlGetComparedTrigger(table.TableName),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            when = ReadTriggerCondition(definition!) ?? when;
        }
        catch (DbException ex) when (!DmDatabaseErrors.IsDeadlock(ex))
        {
            // Applying the trigger anyway is always correct, and gives the error if there is one
        }

        await ExecuteAsync(db, $"ROLLBACK TO SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await ExecuteAsync(db, $"RELEASE SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return when;
    }

    private DmPostgreSqlTrigger ReadTrigger(string? schemaName, PostgreSqlTriggerRow row)
    {
        var body = PostgreSqlTriggerSource.Read(row.FunctionSource);
        var isInTableSchema = row.FunctionSchema.Equals(
            NormalizeSchemaName(schemaName) ?? DefaultSchema,
            StringComparison.OrdinalIgnoreCase
        );
        var function = isInTableSchema
            ? WriteFunctionName(row.FunctionName)
            : $"{WriteFunctionName(row.FunctionSchema)}.{WriteFunctionName(row.FunctionName)}";
        var arguments = Encoding.UTF8.GetString(Convert.FromHexString(row.Arguments)).Split('\0')[..^1];
        return new DmPostgreSqlTrigger(
            row.Name,
            (row.Type & 2) != 0 ? DmPostgreSqlTriggerTiming.Before : DmPostgreSqlTriggerTiming.After,
            ((row.Type & 4) != 0 ? DmPostgreSqlTriggerEvents.Insert : 0)
                | ((row.Type & 8) != 0 ? DmPostgreSqlTriggerEvents.Delete : 0)
                | ((row.Type & 16) != 0 ? DmPostgreSqlTriggerEvents.Update : 0)
                | ((row.Type & 32) != 0 ? DmPostgreSqlTriggerEvents.Truncate : 0),
            body,
            body is null ? function : null,
            arguments,
            ReadTriggerCondition(row.Definition),
            row.Columns?.Split(", "),
            (row.Type & 1) == 0,
            row.OldTable,
            row.NewTable,
            row.IsConstraint,
            row.IsDeferrable,
            row.IsInitiallyDeferred,
            body is not null && row.IsSecurityDefiner,
            row.Enabled != "D"
        )
        {
            StoredFunction = new PostgreSqlTriggerFunction
            {
                SchemaName = row.FunctionSchema,
                FunctionName = row.FunctionName,
                Source = row.FunctionSource,
                IsOwn = body is not null && row.FunctionUses == 1,
            },
            StoredComment = row.Comment,
            OtherFeatures = row.Enabled switch
            {
                "A" => "its firing mode, ENABLE ALWAYS",
                "R" => "its firing mode, ENABLE REPLICA",
                _ when body is not null && row.FunctionUses == 1 && row.FunctionSettings is not null =>
                    $"the settings of its function, {row.FunctionSettings}",
                _ => null,
            },
        };
    }

    /// <summary>
    /// Finds the condition in the definition of a trigger, as PostgreSQL writes it.
    /// </summary>
    private static string? ReadTriggerCondition(string definition) =>
        TriggerConditionRegex().Match(definition) is { Success: true } match ? match.Groups[1].Value : null;

    // The definition ends with the function and its arguments, which are in quotes
    [GeneratedRegex(
        @"\bFOR EACH (?:ROW|STATEMENT) WHEN \((.*)\) EXECUTE FUNCTION (?:""[^""]*""|[^""'(])+\((?:'(?:[^']|'')*'|[^'])*\)$",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex TriggerConditionRegex();

    [GeneratedRegex(@"^(?:(?<schema>\w+|""(?:[^""]|"""")+"")\.)?(?<name>\w+|""(?:[^""]|"""")+"")$", RegexOptions.CultureInvariant)]
    private static partial Regex FunctionNameRegex();

    /// <summary>
    /// Writes the name of a function in the way that a model has it: in quotes only when it needs them.
    /// </summary>
    private static string WriteFunctionName(string name) =>
        name.All(c => char.IsLetterOrDigit(c) || c == '_') ? name : $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private string? NormalizeTableName(string? name) => name is null ? null : NormalizeName(name);

    private (string? Schema, string Name) ParseTriggerFunction(string? schemaName, string function)
    {
        static string? Unquote(Group part) =>
            !part.Success ? null
            : part.Value[0] == '"' ? part.Value[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal)
            : part.Value;

        var match = FunctionNameRegex().Match(ReplaceSchemaPlaceholder(schemaName, function));
        return match.Success
            ? (Unquote(match.Groups["schema"]), Unquote(match.Groups["name"])!)
            : throw new ArgumentException($"'{function}' is not the name of a function.", nameof(function));
    }

    private string QuoteTriggerFunction(string? schemaName, string function)
    {
        var (schema, name) = ParseTriggerFunction(schemaName, function);
        return $"{QuoteStoredName(schema ?? NormalizeSchemaName(schemaName) ?? DefaultSchema)}.{QuoteStoredName(name)}";
    }

    private string DescribeTriggerFunction(string? schemaName, string function)
    {
        var (schema, name) = ParseTriggerFunction(schemaName, function);
        return schema is null || schema == (NormalizeSchemaName(schemaName) ?? DefaultSchema)
            ? WriteFunctionName(name)
            : $"{WriteFunctionName(schema)}.{WriteFunctionName(name)}";
    }
}
