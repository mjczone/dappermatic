using System.Text.Json;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public class DmTableTests
{
    /// <summary>
    /// The guide says so. If this starts to work, every part has to come back: an index in a list of <see cref="DmIndex"/>
    /// is written without the features of <see cref="DmPostgreSqlIndex"/>, for example, and that must not be lost silently.
    /// </summary>
    [Fact]
    public void A_table_cannot_be_written_as_json()
    {
        var table = new DmTable("app", "items", [new DmColumn("id", typeof(int))]);
        Assert.Throws<NotSupportedException>(() => JsonSerializer.Serialize(table));
    }
}
