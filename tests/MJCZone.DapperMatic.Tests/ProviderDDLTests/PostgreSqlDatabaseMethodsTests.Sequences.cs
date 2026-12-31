using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task A_sequence_that_belongs_to_a_column_exists_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await db.ExecuteAsync(
            """
            CREATE TABLE my_app.sq_items (id serial PRIMARY KEY, number int, other int GENERATED ALWAYS AS IDENTITY);
            CREATE SEQUENCE my_app.sq_numbers OWNED BY my_app.sq_items.number
            """
        );
        Assert.True(await db.DoesSequenceExistAsync("my_app", "sq_numbers"));
        Assert.False(await db.CreateSequenceIfNotExistsAsync(new DmSequence("my_app", "sq_numbers")));
        Assert.True(await db.AlterSequenceIfExistsAsync(new DmSequence("my_app", "sq_numbers", incrementBy: 5)));
        Assert.Equal(5, (await db.GetSequenceAsync("my_app", "sq_numbers"))!.IncrementBy);
        Assert.False(await db.CreateSequenceIfNotExistsAsync(new DmSequence("my_app", "sq_items_other_seq")));

        // The list has only those that do not belong to a column
        Assert.Empty(await db.GetSequenceNamesAsync("my_app"));
        Assert.True(await db.DropSequenceIfExistsAsync("my_app", "sq_numbers"));
    }
}
