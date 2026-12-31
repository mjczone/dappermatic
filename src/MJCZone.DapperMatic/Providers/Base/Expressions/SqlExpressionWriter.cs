using System.Globalization;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// Writes an expression in the SQL of one database. What the database cannot do is refused with a
/// <see cref="SqlTranslationException"/>.
/// </summary>
/// <param name="quoteName">Puts the quotes of the database around a name.</param>
internal abstract class SqlExpressionWriter(Func<string, string> quoteName)
{
    /// <summary>
    /// Gets or sets whether LIKE distinguishes A from a in the database that the SQL comes from, or null when that depends on
    /// the collation.
    /// </summary>
    public bool? SourceLikeMatchesCase { get; set; }

    /// <summary>
    /// Gets whether LIKE distinguishes A from a, or null when that depends on the collation.
    /// </summary>
    protected internal virtual bool? LikeMatchesCase => null;

    /// <summary>
    /// Gets the database.
    /// </summary>
    protected abstract DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets a value indicating whether a check can use a value that changes, such as the current time.
    /// </summary>
    protected virtual bool AllowsChangesInChecks => true;

    /// <summary>
    /// Writes the condition of a check constraint.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The SQL.</returns>
    public string WriteCheck(SqlExpression condition) =>
        condition.Changes && !AllowsChangesInChecks
            ? throw new SqlTranslationException("this database does not allow a value that changes in a check")
            : Condition(condition);

    /// <summary>
    /// Writes the condition of an index.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteIndexCondition(SqlExpression condition) => Condition(RequireConstant(condition));

    /// <summary>
    /// Writes an expression that is the key of an index.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The SQL, in parentheses.</returns>
    public string WriteIndexKey(SqlExpression expression) => $"({Value(RequireConstant(expression))})";

    /// <summary>
    /// Writes the default of a column.
    /// </summary>
    /// <param name="value">The default.</param>
    /// <param name="columnType">The type of the column in this database.</param>
    /// <returns>The SQL, in parentheses unless it is a value that is written out.</returns>
    public virtual string WriteDefault(SqlExpression value, string columnType) =>
        value is SqlExpression.Literal ? Value(value) : $"({Value(value)})";

    /// <summary>
    /// Writes the expression of a generated column.
    /// </summary>
    /// <param name="value">The expression.</param>
    /// <param name="column">The column.</param>
    /// <param name="columnType">The type of the column in this database.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteGenerated(SqlExpression value, DmColumn column, string columnType) => Value(value);

    /// <summary>
    /// Writes an expression where the database needs a condition.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Condition(SqlExpression expression) =>
        expression switch
        {
            { Kind: SqlValueKind.Boolean } => $"{Operand(expression)} = 1",
            SqlExpression.Not not => $"NOT ({Condition(not.Operand)})",
            SqlExpression.IsNull test => $"{Operand(test.Operand)} IS {(test.IsNot ? "NOT " : string.Empty)}NULL",
            SqlExpression.In list =>
                $"{Operand(list.Operand)} {(list.IsNot ? "NOT " : string.Empty)}IN ({string.Join(", ", list.Items.Select(Value))})",
            SqlExpression.Binary { Operator: SqlOperator.And } and =>
                $"{Side(and.Left, SqlOperator.And)} AND {Side(and.Right, SqlOperator.And)}",
            SqlExpression.Binary { Operator: SqlOperator.Or } or =>
                $"{Side(or.Left, SqlOperator.Or)} OR {Side(or.Right, SqlOperator.Or)}",
            SqlExpression.Binary { Operator: SqlOperator.Like } like =>
                Like(like),
            SqlExpression.Binary comparison =>
                $"{Operand(comparison.Left)} {Symbol(comparison.Operator)} {Operand(comparison.Right)}",
            _ => throw new SqlTranslationException("a condition is needed, not a value"),
        };

    /// <summary>
    /// Writes a comparison with a pattern.
    /// </summary>
    /// <param name="like">The comparison.</param>
    /// <returns>The SQL.</returns>
    protected string Like(SqlExpression.Binary like) =>
        LikeMatchesCase is { } own
        && SourceLikeMatchesCase is { } other
        && own != other
        && like.Right is SqlExpression.Literal pattern
        && pattern.Text.Any(char.IsLetter)
            ? throw new SqlTranslationException("LIKE distinguishes A from a in only one of the two databases")
            : $"{Operand(like.Left)} LIKE {Pattern(like.Right)}";

    /// <summary>
    /// Writes an expression where the database needs a value.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The SQL.</returns>
    protected string Value(SqlExpression expression) =>
        expression switch
        {
            { Kind: SqlValueKind.Condition } => ConditionAsValue(expression),
            SqlExpression.Literal literal => Literal(literal),
            SqlExpression.Column column => quoteName(column.Name),
            SqlExpression.Negation negation => $"-({Value(negation.Operand)})",
            SqlExpression.Binary { Operator: SqlOperator.Concat } join => Concat(join),
            SqlExpression.Binary { Operator: SqlOperator.Divide } division => Divide(division),
            SqlExpression.Binary { Operator: SqlOperator.DivideIntegers } division => DivideIntegers(division),
            SqlExpression.Binary calculation =>
                $"{Operand(calculation.Left)} {Symbol(calculation.Operator)} {Operand(calculation.Right)}",
            SqlExpression.Case choice => string.Concat(
                "CASE",
                string.Concat(choice.Whens.Select(w => $" WHEN {Condition(w.Condition)} THEN {Value(w.Result)}")),
                choice.Else is null ? string.Empty : $" ELSE {Value(choice.Else)}",
                " END"
            ),
            SqlExpression.Function function => Function(function),
            SqlExpression.Cast cast => Cast(cast),
            _ => throw new SqlTranslationException("DapperMatic cannot write this expression"),
        };

    /// <summary>
    /// Writes an expression as a part of another one, in parentheses when it needs them.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The SQL.</returns>
    protected string Operand(SqlExpression expression) =>
        expression is SqlExpression.Literal or SqlExpression.Column or SqlExpression.Function
            ? Value(expression)
            : $"({Value(expression)})";

    /// <summary>
    /// Writes a condition where the database needs a value.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The SQL.</returns>
    protected virtual string ConditionAsValue(SqlExpression condition) => $"({Condition(condition)})";

    /// <summary>
    /// Writes a value that is written out.
    /// </summary>
    /// <param name="literal">The value.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Literal(SqlExpression.Literal literal) =>
        literal.Kind switch
        {
            SqlValueKind.Null => "NULL",
            SqlValueKind.Boolean when literal.Text == "1" => CommonProviderDefaultExpressions.TrueValue(ProviderType),
            SqlValueKind.Boolean => CommonProviderDefaultExpressions.FalseValue(ProviderType),
            SqlValueKind.Integer or SqlValueKind.Decimal or SqlValueKind.Float => literal.Text,
            _ => Text(literal.Text),
        };

    /// <summary>
    /// Writes a text in quotes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Text(string text) => $"'{text.Replace("'", "''", StringComparison.Ordinal)}'";

    /// <summary>
    /// Writes the pattern of LIKE.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Pattern(SqlExpression pattern) => Value(pattern);

    /// <summary>
    /// Writes two texts that are joined.
    /// </summary>
    /// <param name="join">The texts.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Concat(SqlExpression.Binary join) => string.Join(" || ", GetJoined(join).Select(Operand));

    /// <summary>
    /// Writes a division that keeps the decimals.
    /// </summary>
    /// <param name="division">The division.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Divide(SqlExpression.Binary division)
    {
        // A decimal without decimals would look like a whole number, and the division would lose its decimals
        string Side(SqlExpression side) =>
            side is SqlExpression.Literal { Kind: SqlValueKind.Decimal or SqlValueKind.Float } literal
            && !literal.Text.Contains('.', StringComparison.Ordinal)
                ? $"{literal.Text}.0"
                : Operand(side);

        return $"{Side(division.Left)} / {Side(division.Right)}";
    }

    /// <summary>
    /// Writes a division of whole numbers that leaves out the remainder.
    /// </summary>
    /// <param name="division">The division.</param>
    /// <returns>The SQL.</returns>
    protected virtual string DivideIntegers(SqlExpression.Binary division) =>
        $"{Operand(division.Left)} / {Operand(division.Right)}";

    /// <summary>
    /// Writes a function.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Function(SqlExpression.Function function) =>
        function.Name switch
        {
            SqlFunction.Coalesce => Call("COALESCE", function),
            SqlFunction.NullIf => Call("NULLIF", function),
            SqlFunction.Upper => Call("UPPER", function),
            SqlFunction.Lower => Call("LOWER", function),
            SqlFunction.Trim => Call("TRIM", function),
            SqlFunction.TrimStart => Call("LTRIM", function),
            SqlFunction.TrimEnd => Call("RTRIM", function),
            SqlFunction.Length => Call("LENGTH", function),
            SqlFunction.ByteLength => Call("OCTET_LENGTH", function),
            SqlFunction.Substring => Call("SUBSTR", function),
            SqlFunction.Replace => Call("REPLACE", function),
            SqlFunction.Abs => Call("ABS", function),
            SqlFunction.Round => Call("ROUND", function),
            SqlFunction.Ceiling => Call("CEILING", function),
            SqlFunction.Floor => Call("FLOOR", function),
            SqlFunction.Year => Call("YEAR", function),
            SqlFunction.Month => Call("MONTH", function),
            SqlFunction.Day => Call("DAY", function),
            SqlFunction.NewGuid => CommonProviderDefaultExpressions.NewGuid(ProviderType),
            _ => throw new SqlTranslationException($"DapperMatic cannot write {function.Name} for this database"),
        };

    /// <summary>
    /// Writes a cast.
    /// </summary>
    /// <param name="cast">The cast.</param>
    /// <returns>The SQL.</returns>
    protected virtual string Cast(SqlExpression.Cast cast) => $"CAST({Value(cast.Operand)} AS {CastType(cast)})";

    /// <summary>
    /// Writes the type of a cast.
    /// </summary>
    /// <param name="cast">The cast.</param>
    /// <returns>The SQL.</returns>
    protected virtual string CastType(SqlExpression.Cast cast) =>
        cast.Kind switch
        {
            // Twenty digits are enough for every whole number
            SqlValueKind.Decimal => string.Create(
                CultureInfo.InvariantCulture,
                $"decimal({cast.Precision ?? 20}, {cast.Scale ?? 0})"
            ),
            SqlValueKind.Date => "date",
            _ => throw new SqlTranslationException($"DapperMatic cannot write a cast to {cast.Kind} for this database"),
        };

    /// <summary>
    /// Writes a function with its arguments.
    /// </summary>
    /// <param name="name">The name of the function in this database.</param>
    /// <param name="function">The function.</param>
    /// <returns>The SQL.</returns>
    protected string Call(string name, SqlExpression.Function function) =>
        $"{name}({string.Join(", ", function.Arguments.Select(Value))})";

    /// <summary>
    /// Gets the texts that are joined, without the joins between them.
    /// </summary>
    /// <param name="expression">The joined texts.</param>
    /// <returns>The texts.</returns>
    protected static IEnumerable<SqlExpression> GetJoined(SqlExpression expression) =>
        expression is SqlExpression.Binary { Operator: SqlOperator.Concat } join
            ? GetJoined(join.Left).Concat(GetJoined(join.Right))
            : [expression];

    private static SqlExpression RequireConstant(SqlExpression expression) =>
        expression.Changes ? throw new SqlTranslationException("an index cannot use a value that changes") : expression;

    private static string Symbol(SqlOperator op) =>
        op switch
        {
            SqlOperator.Add => "+",
            SqlOperator.Subtract => "-",
            SqlOperator.Multiply => "*",
            SqlOperator.Modulo => "%",
            SqlOperator.Equal => "=",
            SqlOperator.NotEqual => "<>",
            SqlOperator.Less => "<",
            SqlOperator.LessOrEqual => "<=",
            SqlOperator.Greater => ">",
            SqlOperator.GreaterOrEqual => ">=",
            _ => throw new SqlTranslationException($"DapperMatic cannot write {op}"),
        };

    // One side of AND or OR. Only the other one of the two needs parentheses there.
    private string Side(SqlExpression side, SqlOperator op) =>
        side is SqlExpression.Binary { Operator: SqlOperator.And or SqlOperator.Or } inner && inner.Operator != op
            ? $"({Condition(side)})"
            : Condition(side);
}
