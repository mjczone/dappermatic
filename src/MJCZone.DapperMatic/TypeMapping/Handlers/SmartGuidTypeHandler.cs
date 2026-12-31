using System.Data;
using System.Globalization;
using Dapper;

namespace MJCZone.DapperMatic.TypeMapping.Handlers;

/// <summary>
/// Reads a <see cref="Guid"/> back from text or bytes, which is how SQLite drivers return one.
/// </summary>
/// <remarks>
/// Dapper writes a Guid itself, so only <see cref="Parse"/> is used.
/// </remarks>
internal sealed class SmartGuidTypeHandler : SqlMapper.TypeHandler<Guid>
{
    /// <inheritdoc />
    public override void SetValue(IDbDataParameter parameter, Guid value) => parameter.Value = value;

    /// <inheritdoc />
    public override Guid Parse(object value) =>
        value switch
        {
            Guid guid => guid,
            byte[] { Length: 16 } bytes => new Guid(bytes),
            _ => Guid.Parse(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty),
        };
}
