namespace MJCZone.DapperMatic.Providers.Base.Expressions;

#pragma warning disable SA1313 // The parameters of a record are its properties

/// <summary>
/// An expression in SQL, in a form that belongs to no database. A <see cref="SqlExpressionReader"/> makes it from the SQL of one
/// database, and a <see cref="SqlExpressionWriter"/> writes it as SQL for another one.
/// </summary>
/// <param name="Kind">What the expression gives.</param>
internal abstract record SqlExpression(SqlValueKind Kind)
{
    /// <summary>
    /// Gets a value indicating whether the expression gives a number.
    /// </summary>
    public bool IsNumber => Kind is SqlValueKind.Integer or SqlValueKind.Decimal or SqlValueKind.Float;

    /// <summary>
    /// Gets the expressions that this one is made of.
    /// </summary>
    public virtual IEnumerable<SqlExpression> Parts => [];

    /// <summary>
    /// Gets a value indicating whether the expression can give another value each time.
    /// </summary>
    public bool Changes =>
        this is Function { Name: >= SqlFunction.Now and <= SqlFunction.NewGuid } || Parts.Any(p => p.Changes);

    /// <summary>
    /// A value that is written out.
    /// </summary>
    /// <param name="Text">The text, the number, 1 or 0 for true or false, or a date as year-month-day.</param>
    /// <param name="Kind">The kind of the value.</param>
    public sealed record Literal(string Text, SqlValueKind Kind) : SqlExpression(Kind);

    /// <summary>
    /// A column of the table.
    /// </summary>
    /// <param name="Name">The name of the column in the model.</param>
    /// <param name="Kind">The kind of its values.</param>
    /// <param name="Length">The length of a text, or null when it has no limit or none is known.</param>
    public sealed record Column(string Name, SqlValueKind Kind, int? Length = null) : SqlExpression(Kind);

    /// <summary>
    /// A number with the other sign.
    /// </summary>
    /// <param name="Operand">The number.</param>
    public sealed record Negation(SqlExpression Operand) : SqlExpression(Operand.Kind)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => [Operand];
    }

    /// <summary>
    /// The opposite of a condition.
    /// </summary>
    /// <param name="Operand">The condition.</param>
    public sealed record Not(SqlExpression Operand) : SqlExpression(SqlValueKind.Condition)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => [Operand];
    }

    /// <summary>
    /// An operator with its two sides.
    /// </summary>
    /// <param name="Operator">The operator.</param>
    /// <param name="Left">The left side.</param>
    /// <param name="Right">The right side.</param>
    /// <param name="Kind">The kind of the result.</param>
    public sealed record Binary(SqlOperator Operator, SqlExpression Left, SqlExpression Right, SqlValueKind Kind)
        : SqlExpression(Kind)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => [Left, Right];
    }

    /// <summary>
    /// A test for null.
    /// </summary>
    /// <param name="Operand">The value.</param>
    /// <param name="IsNot">Whether the value must not be null.</param>
    public sealed record IsNull(SqlExpression Operand, bool IsNot) : SqlExpression(SqlValueKind.Condition)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => [Operand];
    }

    /// <summary>
    /// A test whether a value is one of a list.
    /// </summary>
    /// <param name="Operand">The value.</param>
    /// <param name="Items">The list.</param>
    /// <param name="IsNot">Whether the value must not be in the list.</param>
    public sealed record In(SqlExpression Operand, IReadOnlyList<SqlExpression> Items, bool IsNot)
        : SqlExpression(SqlValueKind.Condition)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => [Operand, .. Items];
    }

    /// <summary>
    /// The first result whose condition is true.
    /// </summary>
    /// <param name="Whens">The conditions and their results.</param>
    /// <param name="Else">The result when no condition is true, or null.</param>
    /// <param name="Kind">The kind of the results.</param>
    public sealed record Case(
        IReadOnlyList<(SqlExpression Condition, SqlExpression Result)> Whens,
        SqlExpression? Else,
        SqlValueKind Kind
    ) : SqlExpression(Kind)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts =>
            Whens.SelectMany(w => new[] { w.Condition, w.Result }).Concat(Else is null ? [] : [Else]);
    }

    /// <summary>
    /// A function with its arguments.
    /// </summary>
    /// <param name="Name">The function.</param>
    /// <param name="Arguments">The arguments.</param>
    /// <param name="Kind">The kind of the result.</param>
    public sealed record Function(SqlFunction Name, IReadOnlyList<SqlExpression> Arguments, SqlValueKind Kind)
        : SqlExpression(Kind)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => Arguments;
    }

    /// <summary>
    /// A value as another kind.
    /// </summary>
    /// <param name="Operand">The value.</param>
    /// <param name="Kind">The other kind.</param>
    /// <param name="Precision">The precision of a decimal, or null.</param>
    /// <param name="Scale">The scale of a decimal, or null.</param>
    public sealed record Cast(SqlExpression Operand, SqlValueKind Kind, int? Precision = null, int? Scale = null)
        : SqlExpression(Kind)
    {
        /// <inheritdoc/>
        public override IEnumerable<SqlExpression> Parts => [Operand];
    }
}
