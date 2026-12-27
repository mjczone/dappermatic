using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;

namespace MJCZone.DapperMatic.TypeMapping.Handlers;

/// <summary>
/// Sends a <see cref="DateTime"/> to SQL Server as <c>datetime2</c>. Dapper leaves the type to the driver, which
/// picks <c>datetime</c>: that rounds the time to about 3 milliseconds and refuses years before 1753. Other drivers
/// pick the right type themselves and are left to.
/// </summary>
internal sealed class SmartDateTimeTypeHandler : SqlMapper.TypeHandler<DateTime>
{
    /// <inheritdoc />
    public override void SetValue(IDbDataParameter parameter, DateTime value)
    {
        if (ProviderParameter.IsSqlServer(parameter))
        {
            parameter.DbType = DbType.DateTime2;
        }
        else if (ProviderParameter.IsNpgsql(parameter))
        {
            // Npgsql chooses timestamp or timestamptz from the value's Kind, unless a type was set: DynamicParameters
            // sets one before it calls a handler.
            (parameter as DbParameter)?.ResetDbType();
        }
        else
        {
            parameter.DbType = DbType.DateTime;
        }

        parameter.Value = value;
    }

    /// <inheritdoc />
    public override DateTime Parse(object value) =>
        value switch
        {
            DateTime dateTime => dateTime,
            DateOnly date => date.ToDateTime(TimeOnly.MinValue), // Npgsql 10 reads a date column as one
            _ => Convert.ToDateTime(value, CultureInfo.InvariantCulture),
        };
}
