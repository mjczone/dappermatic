using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Turns row-level security on for a PostgreSQL table. The other databases ignore it.
/// </summary>
/// <remarks>
/// A policy turns it on by itself, so this is needed only for <see cref="Force"/>, or for a table without policies, whose
/// rows only its owner can use.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DmPostgreSqlRowSecurityAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Gets or sets a value indicating whether the policies also apply to the owner of the table.
    /// </summary>
    public bool Force { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => [new DmPostgreSqlRowSecurity(Force)];
}
