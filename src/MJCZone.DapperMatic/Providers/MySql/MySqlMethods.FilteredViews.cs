using System.Data;
using System.Text;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesFilteredViewExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await GetFilteredViewAsync(db, schemaName, tableName, viewName, tx, cancellationToken).ConfigureAwait(false)
            is not null;

    /// <inheritdoc/>
    public virtual async Task<DmMySqlFilteredView?> GetFilteredViewAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        var views = await GetFilteredViewsAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        return views.Find(v => v.Name.Equals(NormalizeName(viewName), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetFilteredViewNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetFilteredViewsAsync(db, schemaName, tableName, viewNameFilter, tx, cancellationToken)
                    .ConfigureAwait(false)
            ).Select(v => v.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<List<DmMySqlFilteredView>> GetFilteredViewsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        var stored = await GetStoredFilteredViewsAsync(db, schemaName, viewNameFilter, tx, cancellationToken).ConfigureAwait(false);
        return
        [
            .. stored
                .Where(v => NormalizeName(tableName).Equals(v.TableName, StringComparison.OrdinalIgnoreCase))
                .Select(v => v.View!),
        ];
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreateFilteredViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(view);
        var columns = await GetViewableColumnsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        if (columns.Count == 0)
        {
            throw TableNotFound(schemaName, tableName);
        }

        // Any view with this name stands in the way, also one that does something else
        if (await DoesViewExistAsync(db, schemaName, view.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlCreateFilteredView(schemaName, tableName, view, columns),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateFilteredViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        string where,
        bool checkWrites = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateFilteredViewIfNotExistsAsync(
            db,
            schemaName,
            tableName,
            new DmMySqlFilteredView(viewName, where, checkWrites),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual async Task<bool> AlterFilteredViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(view);
        if (
            !await DoesFilteredViewExistAsync(db, schemaName, tableName, view.Name, tx, cancellationToken).ConfigureAwait(false)
        )
        {
            return false;
        }

        var columns = await GetViewableColumnsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(
                db,
                SqlCreateFilteredView(schemaName, tableName, view, columns),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameFilteredViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newViewName);
        RequireSupportedName("view", newViewName, tableName);

        if (!await DoesFilteredViewExistAsync(db, schemaName, tableName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameFilteredView(schemaName, viewName, newViewName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropFilteredViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesFilteredViewExistAsync(db, schemaName, tableName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropView(schemaName, viewName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The filtered views of the table go along with it, as policies do on the other databases. MySQL drops the constraints
    /// and indexes itself. Dropped one by one, they would be gone when it refuses to drop the table, and it does not drop the
    /// index that an auto-incremented column needs.
    /// </remarks>
    public override async Task<bool> DropTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        if (table is null)
        {
            return false;
        }

        var views = await GetFilteredViewNamesAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);

        // The table first: it stays when a foreign key uses it, and then the application still needs the views
        await ExecuteAsync(
                db,
                SqlDropTable(table.SchemaName, table.TableName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        foreach (var view in views)
        {
            await ExecuteAsync(db, SqlDropView(schemaName, view), tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// Gets the views of the database, with what DapperMatic noted in those that it created.
    /// </summary>
    private async Task<List<MySqlStoredFilteredView>> GetStoredFilteredViewsAsync(
        IDbConnection db,
        string? schemaName,
        string? viewNameFilter,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetFilteredViews(schemaName, viewNameFilter);
        var rows = await QueryAsync<(string Name, string Definition, string SecurityType, string CheckOption)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var views = new List<MySqlStoredFilteredView>();
        foreach (var row in rows)
        {
            // The server writes the text of a view in its own way, so the note is what tells the condition
            if (FilteredViewNote().Matches(row.Definition).LastOrDefault() is not { } note)
            {
                views.Add(new MySqlStoredFilteredView(row.Name, null, null, false, []));
                continue;
            }

            var view = new DmMySqlFilteredView(row.Name, Decode(note.Groups[2].Value), row.CheckOption == "CASCADED");
            var columns = await GetViewableColumnsAsync(db, schemaName, row.Name, tx, cancellationToken).ConfigureAwait(false);
            views.Add(
                new MySqlStoredFilteredView(
                    row.Name,
                    Decode(note.Groups[1].Value),
                    view,
                    row.SecurityType == "DEFINER",
                    columns
                )
            );
        }

        return views;
    }

    /// <summary>
    /// Gets the columns of a table or view that <c>SELECT *</c> returns.
    /// </summary>
    private async Task<List<string>> GetViewableColumnsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetViewableColumns(schemaName, tableName);
        return await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private static string Decode(string text) => Encoding.UTF8.GetString(Convert.FromBase64String(text));

    [GeneratedRegex("dapper_matic:([A-Za-z0-9+/=]+):([A-Za-z0-9+/=]+)")]
    private static partial Regex FilteredViewNote();
}
