#if NET11_0_OR_GREATER
using System.Text.Json.Serialization;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.TypeMapping;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DapperMaticDmlTypeMappingTests
{
    /// <summary>
    /// A C# union in an application's model is stored as JSON like any other type of its own, holding whichever case
    /// the value has, with nothing registered. The library targets .NET 10, which knows no unions: the serializer
    /// that comes with the application's runtime does. The JSON does not name the case, so a union with more than one
    /// object case needs the serializer's structural classifier; without it, it is written but cannot be read back.
    /// </summary>
    [Fact]
    protected virtual async Task Unions_are_stored_as_json_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, null);
        DapperMaticTypeMapping.Initialize(
            new DapperMaticMappingOptions { HandlerPrecedence = TypeHandlerPrecedence.OverrideExisting }
        );

        var table = DmTableFactory.GetTable(typeof(UnionRow));
        await db.CreateTableIfNotExistsAsync(table);

        UnionRow[] rows =
        [
            new() { Id = 1, Reference = 42, Payment = new CardPayment("4242", 12), Tags = [new CardPayment("1", 1), new CashPayment(5m)] },
            new() { Id = 2, Reference = "INV-7", Payment = new CashPayment(12.5m), Maybe = new CashPayment(1m) },
        ];
        await db.ExecuteAsync(
            $"INSERT INTO {table.TableName} (id, payment, reference, maybe, tags) VALUES (@Id, @Payment, @Reference, @Maybe, @Tags)",
            rows
        );

        foreach (var row in await db.QueryAsync<(int Id, string Payment)>($"SELECT id, payment FROM {table.TableName} ORDER BY id"))
        {
            Output.WriteLine($"{row.Id}: {row.Payment}");
        }

        var read = (await db.QueryAsync<UnionRow>($"SELECT * FROM {table.TableName} ORDER BY id")).ToList();
        Assert.Equal(new CardPayment("4242", 12), read[0].Payment.Value);
        Assert.Equal((object)42, read[0].Reference.Value);
        Assert.Equal("INV-7", read[1].Reference.Value);
        Assert.Null(read[0].Maybe);
        Assert.Equal([new CardPayment("1", 1), new CashPayment(5m)], read[0].Tags.Select(t => t.Value));
        Assert.Equal(new CashPayment(12.5m), read[1].Payment.Value);
        Assert.Equal(new CashPayment(1m), read[1].Maybe!.Value.Value);
    }

    public sealed record CardPayment(string LastFour, int Installments);

    public sealed record CashPayment(decimal Tendered);

    [JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]
    public union Payment(CardPayment, CashPayment);

    public union Reference(int, string);

    [DmTable(tableName: "union_rows")]
    public sealed class UnionRow
    {
        [DmPrimaryKeyConstraint]
        [DmColumn("id")]
        public int Id { get; set; }

        [DmColumn("payment")]
        public Payment Payment { get; set; }

        [DmColumn("reference")]
        public Reference Reference { get; set; }

        [DmColumn("maybe", isNullable: true)]
        public Payment? Maybe { get; set; }

        [DmColumn("tags")]
        public List<Payment> Tags { get; set; } = [];
    }
}
#endif
