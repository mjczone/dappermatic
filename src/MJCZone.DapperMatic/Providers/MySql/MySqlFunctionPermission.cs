namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// The permissions of one account on a function.
/// </summary>
internal sealed class MySqlFunctionPermission
{
    /// <summary>Gets or sets the name of the account.</summary>
    public string User { get; set; } = string.Empty;

    /// <summary>Gets or sets the host of the account, which is empty for a role of MariaDB.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>Gets or sets the permissions, as <c>mysql.procs_priv</c> has them.</summary>
    public string Privileges { get; set; } = string.Empty;

    /// <summary>Gets or sets the account of this session.</summary>
    public string? CurrentAccount { get; set; }

    /// <summary>Gets or sets a value indicating whether the permissions stay when the function is dropped.</summary>
    public bool StaysAfterDrop { get; set; }

    /// <summary>
    /// Gets a value indicating whether the server gives these itself when this user creates the function. It does not give the right
    /// to pass them on.
    /// </summary>
    public bool IsAutomatic =>
        $"{User}@{Host}" == CurrentAccount && !Privileges.Contains("Grant", StringComparison.OrdinalIgnoreCase);
}
