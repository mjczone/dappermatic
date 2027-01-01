using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public override bool SupportsSessionValues => true;

    /// <inheritdoc/>
    public override Task SetSessionValuesAsync(
        IDbConnection db,
        IReadOnlyList<KeyValuePair<string, string?>> values,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsOn(db.ConnectionString, "AllowUserVariables", otherwise: false))
        {
            throw new InvalidOperationException(
                "MySQL session values are user variables, which both MySQL drivers refuse unless the connection string has AllowUserVariables=True."
            );
        }

        if (
            IsMySqlData(db)
            && IsOn(db.ConnectionString, "Pooling", otherwise: true)
            && !IsOn(db.ConnectionString, "ConnectionReset", otherwise: false)
        )
        {
            throw new InvalidOperationException(
                "MySql.Data returns connections to its pool with their session values, for the next request to read: add ConnectionReset=True to the connection string, or Pooling=False."
            );
        }

        return base.SetSessionValuesAsync(db, values, tx, cancellationToken);
    }

    /// <inheritdoc/>
    protected override string SqlSetSessionValue(string name) =>
        SessionValueName().IsMatch(name)
            ? $"SET @{name} = @value"
            : throw new ArgumentException($"'{name}' is not a MySQL variable name.", nameof(name));

    // From a parameter, because the connection may be wrapped, by a profiler for example.
    private static bool IsMySqlData(IDbConnection db)
    {
        using var command = db.CreateCommand();
        return command.CreateParameter().GetType().FullName?.StartsWith("MySql.Data.", StringComparison.Ordinal) == true;
    }

    private static bool IsOn(string connectionString, string option, bool otherwise)
    {
        var builder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connectionString };
        var key = builder
            .Keys.Cast<string>()
            .FirstOrDefault(k => k.Replace(" ", string.Empty, StringComparison.Ordinal).Equals(option, StringComparison.OrdinalIgnoreCase));
        return key is null
            ? otherwise
            : Convert.ToString(builder[key], CultureInfo.InvariantCulture)?.Trim().ToUpperInvariant() is "TRUE" or "YES" or "1";
    }

    [GeneratedRegex(@"^[A-Za-z0-9_.$]{1,64}$")]
    private static partial Regex SessionValueName();
}
