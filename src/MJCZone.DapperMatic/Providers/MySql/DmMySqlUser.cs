namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An account of a MySQL or MariaDB server that connects with a password. Every database on the server has the same users.
/// </summary>
public sealed class DmMySqlUser
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlUser"/> class.
    /// </summary>
    /// <param name="userName">The name. Add a host to limit where the user can connect from, as <c>app@10.%</c>.</param>
    /// <param name="password">The password, or null to leave it as it is.</param>
    /// <param name="isLocked">Whether the server refuses the user.</param>
    public DmMySqlUser(string userName, string? password = null, bool isLocked = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        // Every host is the default, and the same user must not have two names here
        Name = WithoutAnyHost(userName);
        if (Name.Length == 0 || Name[0] == '@')
        {
            throw new ArgumentException($"'{userName}' has no user name.", nameof(userName));
        }

        if (password is { Length: 0 })
        {
            throw new ArgumentException("The password is empty.", nameof(password));
        }

        Password = password;
        IsLocked = isLocked;
    }

    /// <summary>
    /// Gets the name, with the host when the user can connect from some hosts only.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the password to set. It is null for a user that was read from the database.
    /// </summary>
    public string? Password { get; }

    /// <summary>
    /// Gets a value indicating whether the server refuses the user.
    /// </summary>
    public bool IsLocked { get; }

    /// <inheritdoc/>
    public override string ToString() => $"user '{Name}'";

    /// <summary>
    /// Leaves out the host of an account that can connect from everywhere. It stays when the name has an @ itself, because
    /// what follows that would then be read as the host.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <returns>The account as DapperMatic writes it.</returns>
    internal static string WithoutAnyHost(string account) =>
        account.EndsWith("@%", StringComparison.Ordinal) && account.IndexOf('@', StringComparison.Ordinal) == account.Length - 2
            ? account[..^2]
            : account;
}
