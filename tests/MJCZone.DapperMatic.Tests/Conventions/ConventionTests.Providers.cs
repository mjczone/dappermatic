using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MJCZone.DapperMatic.Tests.Conventions;

public partial class ConventionTests
{
    [Fact]
    public void Code_for_one_database_is_in_the_folder_of_that_database()
    {
        var found =
            from file in LibraryFiles.Value
            let own = Databases.FirstOrDefault(d => file.Path.StartsWith($"Providers/{d}/", StringComparison.Ordinal))
            from node in file.Syntax.DescendantNodes()
            let database = node switch
            {
                MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "DbProviderType" } } m =>
                    m.Name.Identifier.Text,
                UsingDirectiveSyntax u => Regex.Match(u.ToString(), @"DapperMatic\.Providers\.(\w+)").Groups[1].Value,
                _ => null,
            }
            where Databases.Contains(database) && database != own
            select (file.Path, $"{file.At(node)} {node}");

        AssertOnlyExceptions(
            "Code for one database is in Providers/{Database}, behind IDatabaseMethods with a default in DatabaseMethodsBase.",
            found,
            new()
            {
                ["Models/CommonProviderCheckExpressions.cs"] = "public API that gives one expression for each database",
                ["Models/CommonProviderDefaultExpressions.cs"] = "public API that gives one expression for each database",
                ["Providers/DatabaseMethodsProvider.cs"] = "registers the factory of each database",
                ["Providers/TypeMappingHelpers.cs"] = "reads the names of databases in {mysql:...,postgresql:...}",
            }
        );
    }

    [Fact]
    public void Sql_that_changes_something_comes_from_a_Sql_method()
    {
        var found =
            from file in LibraryFiles.Value
            where !file.Name.EndsWith(".Strings", StringComparison.Ordinal)
            from text in TextsOf(file)
            where ChangeRegex().IsMatch(text.Text)
            select ($"{file.Name}: {Shorten(text.Text)}", $"{file.At(text.Node)} {Shorten(text.Text)}");

        AssertOnlyExceptions(
            "SQL that changes something comes from a Sql... method in {Provider}Methods.Strings.cs.",
            found,
            new()
            {
                ["TableStateLedger: UPDATE {QualifiedName(db)} SET schema_name = @SchemaName, ta"] = "the migrator's own table, the same everywhere",
                ["TableStateLedger: INSERT INTO {QualifiedName(db)} (table_key, schema_name, tab"] = "the migrator's own table, the same everywhere",
                ["PostgreSqlMethods.Functions: CREATE OR REPLACE"] = "an argument of SqlWriteFunction, not a statement",
            }
        );
    }

    [Fact]
    public void A_savepoint_has_a_name_of_its_own()
    {
        var found =
            from file in LibraryFiles.Value
            from text in TextsOf(file)
            let name = Regex.Match(text.Text, @"^\s*(SAVEPOINT|SAVE\s+TRAN(SACTION)?)\s+(\{\w+\}|[^{\s]+)").Groups[3].Value
            where name.Length > 0
            let constant = name[0] == '{' ? FindConstant(text.Node, name[1..^1]) : name
            where constant is not null
            select (constant, $"{file.At(text.Node)} SAVEPOINT {constant}");

        AssertOnlyExceptions(
            "A savepoint has a new name each time, as in NewSavepoint(), because another one can be inside it.",
            found
        );
    }

    [Fact]
    public void A_name_filter_ends_with_its_escape_character()
    {
        var found =
            from file in LibraryFiles.Value
            from text in TextsOf(file)
            from match in LikeRegex().Matches(text.Text)
            select ($"{file.Name}: {match.Value}", $"{file.At(text.Node)} {match.Value}");

        AssertOnlyExceptions(
            "A comparison with a pattern of ToLikeString ends with ESCAPE '!'.",
            found,
            new() { ["SqlExpressionWriter: LIKE {Pattern"] = "a pattern of the application, in a check or a view" }
        );
    }

    private static string Shorten(string sql)
    {
        var line = Regex.Replace(sql.Trim(), @"\s+", " ");
        return line.Length > 60 ? line[..60] : line;
    }

    // The text of each string, with an interpolated value as {...}. Parts of one expression with + are separate texts.
    // Looks in the method first and then in the class, as the compiler does
    private static string? FindConstant(SyntaxNode place, string name) =>
        place
            .Ancestors()
            .Where(a => a is BaseMethodDeclarationSyntax or TypeDeclarationSyntax)
            .SelectMany(scope => scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            .Where(v => v.Identifier.Text == name)
            .Take(1)
            .Where(v =>
                v.Parent?.Parent is LocalDeclarationStatementSyntax { IsConst: true }
                || (v.Parent?.Parent as FieldDeclarationSyntax)?.Modifiers.Any(SyntaxKind.ConstKeyword) == true
            )
            .Select(v => v.Initializer?.Value.ToString().Trim('"'))
            .FirstOrDefault();

    private static IEnumerable<(SyntaxNode Node, string Text)> TextsOf(SourceFile file)
    {
        foreach (var node in file.Syntax.DescendantNodes())
        {
            if (node is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                yield return (node, literal.Token.ValueText);
            }
            else if (node is InterpolatedStringExpressionSyntax interpolated)
            {
                var parts = interpolated.Contents.Select(c =>
                    c is InterpolationSyntax value
                        ? $"{{{value.Expression}}}"
                        : ((InterpolatedStringTextSyntax)c).TextToken.ValueText
                );
                yield return (node, string.Concat(parts));
            }
        }
    }

    // In capitals, as SQL is written here, so that a message such as "Create the table" does not count. Reading the catalog
    // may stay in the method that needs it, and so may savepoints, pragmas, locks and settings of the session.
    [GeneratedRegex(
        @"^\s*(CREATE|ALTER|DROP|TRUNCATE|GRANT|REVOKE|DENY|COMMENT ON|INSERT INTO|UPDATE|DELETE FROM|MERGE|RENAME|REFRESH)\s+\S"
    )]
    private static partial Regex ChangeRegex();

    // Not "(LIKE table)", which copies the columns of a table
    [GeneratedRegex(@"(?<!\()\bLIKE\s+(lower\()?[@{][\w}]+\)?(?!\)?\s+ESCAPE '!')(?![\w}])", RegexOptions.IgnoreCase)]
    private static partial Regex LikeRegex();
}
