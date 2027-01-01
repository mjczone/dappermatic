namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class SqlServerDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task A_schema_cannot_be_renamed_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            db.RenameSchemaIfExistsAsync("my_app", "my_new_app")
        );
        Assert.Contains("TRANSFER", error.Message, StringComparison.Ordinal);
        Assert.True(await db.DoesSchemaExistAsync("my_app"));
        Assert.False(await db.DoesSchemaExistAsync("my_new_app"));
    }
}
