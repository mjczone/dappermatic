namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares columns that the table no longer has. The migrator drops them from a table that still has them.
/// </summary>
/// <remarks>
/// Reconciliation drops only what is declared, and only when it is asked to apply drops. On a table without them, the
/// declaration does nothing. Dropping a column deletes its data.
/// </remarks>
/// <example>
/// [DmDroppedColumns("fax", "legacy_code")]
/// public class Customer { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmDroppedColumnsAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmDroppedColumnsAttribute"/> class.
    /// </summary>
    /// <param name="columnNames">The names in the database.</param>
    public DmDroppedColumnsAttribute(params string[] columnNames)
    {
        ColumnNames = columnNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] ColumnNames { get; }
}
