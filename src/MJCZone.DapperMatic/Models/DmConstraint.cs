namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents a constraint on a table.
/// </summary>
public abstract class DmConstraint
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmConstraint"/> class.
    /// </summary>
    /// <param name="constraintName">The name of the constraint.</param>
    protected DmConstraint(string constraintName)
    {
        ConstraintName = constraintName;
    }

    /// <summary>
    /// Gets the type of the constraint.
    /// </summary>
    public abstract DmConstraintType ConstraintType { get; }

    /// <summary>
    /// Gets or sets the name of the constraint.
    /// </summary>
    public string ConstraintName { get; set; }

    /// <summary>
    /// Gets or sets the names this constraint has had before, most recent first.
    /// </summary>
    /// <remarks>
    /// Reconciliation renames an existing constraint found under one of these names instead of creating a new one.
    /// The names cost nothing to keep: they are only consulted when the current name is missing.
    /// </remarks>
    public List<string> PreviousNames { get; set; } = [];

    /// <summary>
    /// Copies the constraint, so that the copy can get another schema or table name.
    /// </summary>
    /// <returns>The copy.</returns>
    internal DmConstraint Copy() => (DmConstraint)MemberwiseClone();
}
