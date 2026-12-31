namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares the names that a member of a .NET enum with <c>[DmPostgreSqlEnum]</c> has had before.
/// </summary>
/// <example>
/// [DmPostgreSqlEnumValue(PreviousNames = ["Sent"])]
/// Shipped,
/// </example>
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class DmPostgreSqlEnumValueAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the names the member has had before, most recent first. A value under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }
}
