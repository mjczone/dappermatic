using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic;

/// <summary>
/// Methods that work on the model of a table, without a database.
/// </summary>
public static class DmTableExtensions
{
    /// <summary>
    /// Translates a table for another kind of database: its types, defaults, check constraints, generated columns and indexes.
    /// </summary>
    /// <param name="table">The table, for example as <c>GetTableAsync</c> returns it. It does not change.</param>
    /// <param name="target">The database to translate it for.</param>
    /// <param name="source">
    /// The database that the SQL in the table is written for. You need it only when the types of the columns do not say it, as
    /// in a model that you wrote yourself.
    /// </param>
    /// <returns>The translated table, and the parts that DapperMatic could not translate.</returns>
    /// <remarks>
    /// DapperMatic does not guess. It leaves out what it does not know for certain, and lists it in
    /// <see cref="DmTableTranslation.NotTranslated"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when the source is not given and the table does not tell it.</exception>
    public static DmTableTranslation TranslateTo(
        this DmTable table,
        DbProviderType target,
        DbProviderType? source = null
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        return new TableTranslator(
            DatabaseMethodsProvider.GetBuiltInMethods(source ?? GetSource(table)),
            DatabaseMethodsProvider.GetBuiltInMethods(target),
            table
        ).Translate();
    }

    // A table that was read has the type of each column in its own database
    private static DbProviderType GetSource(DmTable table)
    {
        var providers = table
            .Columns.SelectMany(c => c.ProviderDataTypes.Keys)
            .Where(p => p != DbProviderType.Other)
            .Distinct()
            .ToList();
        return providers.Count == 1
            ? providers[0]
            : throw new ArgumentException(
                $"The columns of table '{table.TableName}' do not tell which database its SQL is written for. Pass it as the source.",
                nameof(table)
            );
    }
}
