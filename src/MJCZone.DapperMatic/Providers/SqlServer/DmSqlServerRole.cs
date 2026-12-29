namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A role in a SQL Server database.
/// </summary>
public sealed class DmSqlServerRole
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerRole"/> class.
    /// </summary>
    /// <param name="roleName">The name.</param>
    /// <param name="owner">The user or role that owns the role, or null for the one that creates it.</param>
    public DmSqlServerRole(string roleName, string? owner = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        if (roleName.Length > 128)
        {
            throw new ArgumentException($"The role name '{roleName}' is longer than 128 characters.", nameof(roleName));
        }

        Name = roleName;
        Owner = string.IsNullOrWhiteSpace(owner) ? null : owner;
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the user or role that owns the role, or null for the one that creates it.
    /// </summary>
    public string? Owner { get; }

    /// <inheritdoc/>
    public override string ToString() => $"role '{Name}'";
}
