using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public class IndexKeyTests
{
    [Fact]
    public void Attribute_keys_can_be_expressions()
    {
        var index = Assert.Single(DmTableFactory.GetTable(typeof(User)).Indexes);

        Assert.Equal(["tenant_id", "", "", "first-name", ""], index.Columns.Select(c => c.ColumnName));
        Assert.Equal(
            [null, "lower(email)", "coalesce(name, 'a  b')", null, "(a) + (b)"],
            index.Columns.Select(c => c.Expression)
        );
        Assert.Equal(DmColumnOrder.Descending, index.Columns[2].Order);
        Assert.Equal(["display_name"], index.IncludedColumns);
        Assert.Equal("deleted_at IS NULL", index.Condition);
        Assert.StartsWith("ix_users_tenant_id_lower_email_", index.IndexName);
    }

    [Fact]
    public void A_column_of_the_model_is_never_an_expression()
    {
        var index = Assert.Single(DmTableFactory.GetTable(typeof(Odd)).Indexes);

        Assert.Equal("size (cm)", Assert.Single(index.Columns).ColumnName);
        Assert.Null(index.Columns[0].Expression);
    }

    [Theory]
    [InlineData("date(created_at)", "date", false)]
    [InlineData("created_at > '2026-01-01'::timestamp(3) without time zone", "time", false)]
    [InlineData("created_at > '2026-01-01'::timestamp without time zone AND time > 1", "time", true)]
    [InlineData("cast(created_at as date)", "date", false)]
    [InlineData("status = 'date'", "date", false)]
    [InlineData("(status)::text = 'a'", "status", true)]
    [InlineData("[status]='a'", "status", true)]
    [InlineData("status IN ('a')", "status", true)]
    [InlineData("lower(`email`)", "email", true)]
    [InlineData("old_status = 1", "status", false)]
    public void A_column_in_an_expression_is_found(string expression, string columnName, bool isFound)
    {
        var index = new DmIndex("ix", [DmOrderedColumn.FromExpression(expression)]);

        Assert.Equal(isFound, index.Uses(columnName));
    }

    [DmTable(tableName: "users")]
    [DmIndex(
        columnNames: ["tenant_id", "(lower(email))", "coalesce(name, 'a  b') DESC", "first-name", "((a) + (b))"],
        IncludedColumns = ["display_name"],
        Condition = "deleted_at IS NULL"
    )]
    private sealed class User
    {
        [DmColumn("tenant_id")]
        public int TenantId { get; set; }
    }

    [DmTable(tableName: "odd")]
    [DmIndex(columnNames: ["size (cm)"])]
    private sealed class Odd
    {
        [DmColumn("size (cm)")]
        public int Size { get; set; }
    }
}
