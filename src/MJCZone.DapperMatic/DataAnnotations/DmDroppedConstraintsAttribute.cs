namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares unique, check, default and foreign key constraints that the table no longer has. The migrator drops them from a table that still has them.
/// </summary>
/// <remarks>
/// Reconciliation drops only what is declared, and only when it is asked to apply drops. On a table without them, the
/// declaration does nothing.
/// </remarks>
/// <example>
/// [DmDroppedConstraints("ck_customers_age")]
/// public class Customer { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmDroppedConstraintsAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmDroppedConstraintsAttribute"/> class.
    /// </summary>
    /// <param name="constraintNames">The names in the database.</param>
    public DmDroppedConstraintsAttribute(params string[] constraintNames)
    {
        ConstraintNames = constraintNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] ConstraintNames { get; }
}
