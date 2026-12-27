using MJCZone.DapperMatic.TypeMapping;
using static MJCZone.DapperMatic.TypeMapping.DapperMaticTypeMapping;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// How dates are sent depends on the drivers an application has, and this test process has them all, so the choice is
/// tested apart from the drivers.
/// </summary>
public class DateTimeParameterTests
{
    [Theory]
    // SQL Server alone, or with drivers that take datetime2
    [InlineData(null, true, false, false, "TypeMap")]
    // With Npgsql or System.Data.SQLite
    [InlineData(null, true, false, true, "Handler")]
    // With MySql.Data, whose IN lists a handler breaks
    [InlineData(null, true, true, false, "Unchanged")]
    [InlineData(null, true, true, true, "Unchanged")]
    // Without SQL Server there is nothing to do
    [InlineData(null, false, false, false, "Unchanged")]
    [InlineData(null, false, false, true, "Unchanged")]
    [InlineData(true, true, true, true, "Handler")]
    [InlineData(true, true, true, false, "Handler")]
    [InlineData(true, true, false, false, "TypeMap")]
    [InlineData(false, true, false, false, "Unchanged")]
    public void Dates_are_sent_as_datetime2_where_the_drivers_present_allow_it(
        bool? option,
        bool sqlServer,
        bool mySqlData,
        bool npgsqlOrSystemDataSqlite,
        string expected
    ) => Assert.Equal(expected, ChooseDateTimeParameters(option, sqlServer, mySqlData, npgsqlOrSystemDataSqlite).ToString());
}
