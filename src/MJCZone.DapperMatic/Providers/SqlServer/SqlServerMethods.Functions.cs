using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    /// <remarks>Without those in .NET.</remarks>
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
                await QueryAsync<SqlServerFunctionRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false)
            ).Select(ReadFunction),
        ];
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Altering a function keeps its permissions. SQL Server cannot turn a function that returns a value into one that returns a table,
    /// so then the function is dropped and created again, without them.
    /// </remarks>
    protected override Task ChangeFunctionAsync(
        IDbConnection db,
        DmProviderFunction stored,
        DmProviderFunction function,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var own = (DmSqlServerFunction)function;
        return ((DmSqlServerFunction)stored).ResultKind == own.ResultKind
            ? ExecuteAsync(db, SqlWriteFunction("ALTER", own), tx: tx, cancellationToken: cancellationToken)
            : base.ChangeFunctionAsync(db, stored, function, tx, cancellationToken);
    }

    private static DmSqlServerFunction ReadFunction(SqlServerFunctionRow row)
    {
        if (row.Definition is null)
        {
            return DmSqlServerFunction.Unreadable(row.SchemaName, row.FunctionName, "its text, which is encrypted");
        }

        // CREATE FUNCTION name (parameters) RETURNS type [WITH options] [AS] body
        var sql = row.Definition;
        var tokens = SqlFunctionText.Tokenize(sql);
        var open = tokens.FindIndex(t => t.Value == "(");
        var close = open < 0 ? -1 : SqlFunctionText.FindClosing(tokens, open);
        var returns = close < 0 ? -1 : SqlFunctionText.FindWord(tokens, close, "RETURNS");
        var returnsEnd = returns < 0 ? -1 : SqlFunctionText.FindWord(tokens, returns + 1, "WITH", "AS", "BEGIN", "RETURN");
        var bodyStart = returnsEnd < 0 ? -1 : SqlFunctionText.FindWord(tokens, returnsEnd, "BEGIN", "RETURN");
        if (bodyStart < 0)
        {
            return DmSqlServerFunction.Unreadable(row.SchemaName, row.FunctionName, "a form that DapperMatic does not know");
        }

        var end = tokens.Count;
        while (tokens[end - 1].Value == ";")
        {
            end--;
        }

        var first = bodyStart + 1;
        if (tokens[bodyStart].Value.Equals("BEGIN", StringComparison.OrdinalIgnoreCase))
        {
            end--;
        }
        else if (first < end && tokens[first].Value == "(" && SqlFunctionText.FindClosing(tokens, first) == end - 1)
        {
            first++;
            end--;
        }

        var bodyEnd = end < tokens.Count ? tokens[end].Index : sql.Length;
        var options = sql[tokens[returnsEnd].Index..tokens[bodyStart].Index];
        var features = new List<string>();
        if (row.IsNativelyCompiled)
        {
            features.Add("its native compilation");
        }

        if (options.Contains("INLINE", StringComparison.OrdinalIgnoreCase))
        {
            features.Add("INLINE");
        }

        return new DmSqlServerFunction(
            row.SchemaName,
            row.FunctionName,
            sql[tokens[returns + 1].Index..tokens[returnsEnd].Index],
            sql[(tokens[first - 1].Index + tokens[first - 1].Length)..bodyEnd],
            sql[(tokens[open].Index + 1)..tokens[close].Index],
            row.IsSchemaBound,
            row.ReturnsNullOnNullInput,
            row.ExecuteAs
        )
        {
            OtherFeatures = features.Count == 0 ? null : string.Join(" and ", features),
        };
    }
}
