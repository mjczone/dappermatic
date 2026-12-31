using System.Data;
using System.Globalization;
using Dapper;

namespace MJCZone.DapperMatic.TypeMapping.Handlers;

/// <summary>
/// Reads a <see cref="TimeSpan"/> back from text, or from the <see cref="DateTime"/> that System.Data.SQLite
/// returns for a <c>time</c> column.
/// </summary>
/// <remarks>
/// Dapper writes a TimeSpan itself, so only <see cref="Parse"/> is used.
/// </remarks>
internal sealed class SmartTimeSpanTypeHandler : SqlMapper.TypeHandler<TimeSpan>
{
    /// <inheritdoc />
    public override void SetValue(IDbDataParameter parameter, TimeSpan value) => parameter.Value = value;

    /// <inheritdoc />
    public override TimeSpan Parse(object value) =>
        value switch
        {
            TimeSpan span => span,
            DateTime dateTime => dateTime.TimeOfDay,
            _ => TimeSpan.Parse(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, CultureInfo.InvariantCulture),
        };
}
