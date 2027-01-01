namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Theory]
    [InlineData("my_app")]
    protected virtual async Task Can_perform_simple_crud_on_schemas_Async(string schemaName)
    {
        using var db = await OpenConnectionAsync();

        var supportsSchemas = db.SupportsSchemas();
        if (!supportsSchemas)
        {
            Output.WriteLine("This test requires a database that supports schemas.");
            return;
        }

        var exists = await db.DoesSchemaExistAsync(schemaName);
        if (exists)
        {
            await db.DropSchemaIfExistsAsync(schemaName);
        }

        exists = await db.DoesSchemaExistAsync(schemaName);
        Assert.False(exists);

        Output.WriteLine("Creating schemaName: {0}", schemaName);
        var created = await db.CreateSchemaIfNotExistsAsync(schemaName);
        Assert.True(created);
        exists = await db.DoesSchemaExistAsync(schemaName);
        Assert.True(exists);

        var schemas = await db.GetSchemaNamesAsync();
        Assert.Contains(schemaName, schemas, StringComparer.OrdinalIgnoreCase);

        Output.WriteLine("Dropping schemaName: {0}", schemaName);
        var dropped = await db.DropSchemaIfExistsAsync(schemaName);
        Assert.True(dropped);

        exists = await db.DoesSchemaExistAsync(schemaName);
        Assert.False(exists);
    }

    /// <summary>
    /// Only PostgreSQL can rename a schema. SQL Server says so, and a database without schemas has nothing to rename.
    /// </summary>
    [Fact]
    protected virtual async Task Renaming_a_schema_that_cannot_be_renamed_changes_nothing_Async()
    {
        using var db = await OpenConnectionAsync();

        Assert.Equal(db.GetDbProviderType() == DbProviderType.PostgreSql, db.SupportsSchemaRenames());
        Assert.False(await db.RenameSchemaIfExistsAsync("schema_missing", "schema_renamed"));
        Assert.False(await db.DoesSchemaExistAsync("schema_renamed"));
    }
}
