namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// An expression that DapperMatic cannot translate without a guess. The message is the reason.
/// </summary>
internal sealed class SqlTranslationException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SqlTranslationException"/> class.
    /// </summary>
    /// <param name="message">The reason.</param>
    public SqlTranslationException(string message)
        : base(message) { }
}
