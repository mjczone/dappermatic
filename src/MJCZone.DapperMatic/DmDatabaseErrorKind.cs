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
