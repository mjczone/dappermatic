using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares an exclusion constraint on a PostgreSQL table. The other databases ignore it.
/// </summary>
/// <remarks>The definition is SQL, so it uses the names of columns, not of properties.</remarks>
/// <example>
/// [DmPostgreSqlExclusionConstraint("ex_bookings_room", "USING gist (room_id WITH =, during WITH &amp;&amp;)")]
/// public class Booking { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlExclusionConstraintAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlExclusionConstraintAttribute"/> class.
    /// </summary>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="definition">
    /// What follows <c>EXCLUDE</c> in SQL, such as <c>USING gist (room_id WITH =, during WITH &amp;&amp;)</c>.
    /// </param>
    public DmPostgreSqlExclusionConstraintAttribute(string constraintName, string definition)
    {
        ConstraintName = constraintName;
        Definition = definition;
    }

    /// <summary>
    /// Gets the name of the constraint.
    /// </summary>
    public string ConstraintName { get; }

    /// <summary>
    /// Gets what follows <c>EXCLUDE</c> in SQL.
    /// </summary>
    public string Definition { get; }

    /// <summary>
    /// Gets or sets the names this constraint has had before, most recent first. A constraint under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [new DmPostgreSqlExclusionConstraint(ConstraintName, Definition, PreviousNames)];
}
