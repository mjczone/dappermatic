namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public override bool SupportsSessionValues => true;

    /// <inheritdoc/>
    protected override string SqlSetSessionValue(string name) =>
        name.Length is > 0 and <= 128
            ? "EXEC sp_set_session_context @key = @name, @value = @value, @read_only = 1"
            : throw new ArgumentException($"'{name}' is not a session context key.", nameof(name));
}
