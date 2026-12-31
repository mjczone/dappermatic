using System.Data;
using System.Globalization;
using Dapper;

namespace MJCZone.DapperMatic.TypeMapping.Handlers;

/// <summary>
/// Writes an enum whose numbers are of a type that drivers do not accept in the same way as those numbers, and reads it back.
/// </summary>
/// <remarks>
/// Dapper takes an enum for a number, but looks for the handler of the enum itself. Without one, writing the enum fails.
/// </remarks>
/// <typeparam name="TEnum">The enum.</typeparam>
/// <typeparam name="TNumber">The type of its numbers.</typeparam>
internal sealed class NumericEnumTypeHandler<TEnum, TNumber> : SqlMapper.TypeHandler<TEnum>
    where TEnum : struct, Enum
    where TNumber : struct
{
    private static readonly NumericConversionTypeHandler<TNumber> Numbers = new();

    /// <inheritdoc />
    public override void SetValue(IDbDataParameter parameter, TEnum value) =>
        Numbers.SetValue(parameter, (TNumber)Convert.ChangeType(value, typeof(TNumber), CultureInfo.InvariantCulture));

    /// <inheritdoc />
    public override TEnum Parse(object value) =>
        value switch
        {
            TEnum typed => typed,
            string text => Enum.Parse<TEnum>(text, ignoreCase: true),
            _ => (TEnum)Enum.ToObject(typeof(TEnum), Numbers.Parse(value)),
        };
}
