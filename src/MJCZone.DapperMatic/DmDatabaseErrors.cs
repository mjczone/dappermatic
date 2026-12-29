using System.Data.Common;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic;

/// <summary>
/// What kind of error a database reported, the same on every provider.
/// </summary>
public enum DmDatabaseErrorKind
{
    /// <summary>Not a database error, or one not recognized.</summary>
    Unknown,

    /// <summary>A row with the same primary key or unique value exists.</summary>
    UniqueViolation,

    /// <summary>A row refers to a row that does not exist, or is referred to by rows that do.</summary>
    ForeignKeyViolation,

    /// <summary>A required value is missing.</summary>
    NotNullViolation,

    /// <summary>A value breaks a check constraint.</summary>
    CheckViolation,

    /// <summary>A value is too long, or too large, for its column.</summary>
    ValueOutOfRange,

    /// <summary>A value is not of its column's type.</summary>
    InvalidValue,

    /// <summary>The statement was chosen as a deadlock victim, or its serialization failed: running it again may work.</summary>
    Deadlock,

    /// <summary>The statement or a lock wait timed out.</summary>
    Timeout,

    /// <summary>The database refused the operation to the connection's user.</summary>
    PermissionDenied,

    /// <summary>A table, view, column or other object named in the statement does not exist.</summary>
    ObjectNotFound,

    /// <summary>The database could not be reached or refused the connection.</summary>
    ConnectionFailed,
}

/// <summary>
/// Classifies errors the database drivers throw, by their error codes rather than their messages, without referencing
/// any driver: SQL Server error numbers, PostgreSQL and MySQL SQLSTATEs and error numbers, SQLite result codes.
/// </summary>
public static class DmDatabaseErrors
{
    /// <summary>
    /// Classifies an error, or the first database error it wraps.
    /// </summary>
    /// <param name="exception">The error.</param>
    /// <returns>Its kind; <see cref="DmDatabaseErrorKind.Unknown"/> for an error that is not a database's or not recognized.</returns>
    public static DmDatabaseErrorKind Classify(Exception? exception)
    {
        for (var inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is TimeoutException)
            {
                return DmDatabaseErrorKind.Timeout;
            }

            if (inner is DbException error)
            {
                return DatabaseMethodsProvider.ClassifyError(error) ?? FromSqlState(error.SqlState);
            }
        }

        return DmDatabaseErrorKind.Unknown;
    }

    /// <summary>
    /// Tells whether an error, or the database error it wraps, is one that running the operation again may get past.
    /// </summary>
    /// <param name="exception">The error.</param>
    /// <returns>True for a deadlock, a timeout or a failed connection.</returns>
    public static bool IsTransient(Exception? exception) =>
        Classify(exception) is DmDatabaseErrorKind.Deadlock or DmDatabaseErrorKind.Timeout or DmDatabaseErrorKind.ConnectionFailed;

    /// <summary>
    /// Tells whether an error, or any error it wraps, is a deadlock.
    /// </summary>
    /// <param name="exception">The error.</param>
    /// <returns>True for a deadlock, which running the transaction again may get past.</returns>
    internal static bool IsDeadlock(Exception exception)
    {
        for (var inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is DbException && Classify(inner) == DmDatabaseErrorKind.Deadlock)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Classifies a SQLSTATE, which PostgreSQL and any driver of a standard database reports.
    /// </summary>
    /// <param name="sqlState">The SQLSTATE, or null.</param>
    /// <returns>The kind of error.</returns>
    internal static DmDatabaseErrorKind FromSqlState(string? sqlState) =>
        sqlState switch
        {
            null => DmDatabaseErrorKind.Unknown,
            _ when sqlState.Length == 0 => DmDatabaseErrorKind.Unknown,
            "23505" => DmDatabaseErrorKind.UniqueViolation,
            "23503" => DmDatabaseErrorKind.ForeignKeyViolation,
            "23502" => DmDatabaseErrorKind.NotNullViolation,
            "23514" => DmDatabaseErrorKind.CheckViolation,
            "22001" or "22003" or "22008" => DmDatabaseErrorKind.ValueOutOfRange,
            "22P02" or "22007" or "22018" or "42804" => DmDatabaseErrorKind.InvalidValue,
            "40P01" or "40001" => DmDatabaseErrorKind.Deadlock,
            "57014" or "55P03" => DmDatabaseErrorKind.Timeout,
            "42501" => DmDatabaseErrorKind.PermissionDenied,
            "42P01" or "42703" or "42883" or "3F000" or "3D000" => DmDatabaseErrorKind.ObjectNotFound,
            _ when sqlState.StartsWith("08", StringComparison.Ordinal) || sqlState.StartsWith("28", StringComparison.Ordinal)
                || sqlState == "57P03" => DmDatabaseErrorKind.ConnectionFailed,
            _ => DmDatabaseErrorKind.Unknown,
        };
}
