namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares indexes that the table no longer has. The migrator drops them from a table that still has them.
/// </summary>
/// <remarks>
/// Reconciliation drops only what is declared, and only when it is asked to apply drops. On a table without them, the
/// declaration does nothing.
/// </remarks>
/// <example>
/// [DmDroppedIndexes("ix_customers_fax")]
/// public class Customer { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmDroppedIndexesAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmDroppedIndexesAttribute"/> class.
    /// </summary>
    /// <param name="indexNames">The names in the database.</param>
    public DmDroppedIndexesAttribute(params string[] indexNames)
    {
        IndexNames = indexNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] IndexNames { get; }
}
