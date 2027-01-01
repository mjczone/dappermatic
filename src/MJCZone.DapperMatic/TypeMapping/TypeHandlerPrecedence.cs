namespace MJCZone.DapperMatic.TypeMapping;

/// <summary>
/// Defines how type handler registration should handle conflicts with existing handlers.
/// </summary>
public enum TypeHandlerPrecedence
{
    /// <summary>
    /// Skip registration if handler already exists (don't override user's handlers).
    /// This is the safest option that respects user customizations.
    /// </summary>
    SkipIfExists,

    /// <summary>
    /// Override existing handlers (DapperMatic handlers take precedence).
    /// Use this if you want DapperMatic handlers to always be used.
    /// </summary>
    OverrideExisting,

    /// <summary>
    /// Throw exception if handler already exists (fail fast on conflicts).
    /// Use this during development to detect handler conflicts early.
    /// </summary>
    ThrowIfExists,
}
