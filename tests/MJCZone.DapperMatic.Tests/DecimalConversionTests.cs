using MJCZone.DapperMatic.TypeMapping.Handlers;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// SQLite returns a decimal as a double. Reading one gives the digits that were stored, on every runtime: from
/// .NET 11 on, converting a double to a decimal no longer does.
/// </summary>
public class DecimalConversionTests
{
    [Theory]
    [InlineData(12.34, "12.34")]
    [InlineData(19.99, "19.99")]
    [InlineData(-1234.56, "-1234.56")]
    [InlineData(0.1 + 0.2, "0.3")]
    [InlineData(123456789012.345, "123456789012.345")]
    [InlineData(1e20, "100000000000000000000")]
    [InlineData(1e-10, "0.0000000001")]
    [InlineData(0d, "0")]
    [InlineData(12.34f, "12.34")]
    public void Floating_point_values_are_read_as_the_digits_they_hold(object value, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), new SmartDecimalTypeHandler().Parse(value));

    [Theory]
    [InlineData(1e30)]
    [InlineData(-1e30)]
    public void A_value_too_large_for_a_decimal_is_an_overflow(double value) =>
        Assert.Throws<OverflowException>(() => new SmartDecimalTypeHandler().Parse(value));
}
