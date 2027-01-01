using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MJCZone.DapperMatic.Tests.Conventions;

/// <summary>
/// Checks the rules of STANDARDS.md that a program can check. They read the source files and need no database:
/// <c>dotnet test tests/MJCZone.DapperMatic.Tests --filter FullyQualifiedName~Conventions</c>.
/// </summary>
/// <remarks>
/// Each rule has a list of exceptions, with the reason for each. An exception that is no longer needed fails the test too,
/// so the lists only get shorter. Add one only when the rule is wrong for that code, not to make a test pass.
/// </remarks>
public partial class ConventionTests
{
    private const string Library = "src/MJCZone.DapperMatic";
    private const string Tests = "tests/MJCZone.DapperMatic.Tests";

    private static readonly string[] Databases = ["MySql", "PostgreSql", "Sqlite", "SqlServer"];

    private static readonly string Root = FindRoot();

    private static readonly Lazy<List<SourceFile>> LibraryFiles = new(() => ReadFiles(Library));

    private static readonly Lazy<List<SourceFile>> TestFiles = new(() =>
        ReadFiles(Tests).FindAll(f => !f.Path.StartsWith("Akov.NetDocsProcessor/", StringComparison.Ordinal))
    );

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MJCZone.DapperMatic.sln")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException($"No solution file above {AppContext.BaseDirectory}.");
    }

    private static List<SourceFile> ReadFiles(string folder)
    {
        var root = Path.Combine(Root, folder);
        return
        [
            .. Directory
                .EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Select(path => (Full: path, Path: Path.GetRelativePath(root, path).Replace('\\', '/')))
                .Where(f => !f.Path.StartsWith("bin/", StringComparison.Ordinal))
                .Where(f => !f.Path.StartsWith("obj/", StringComparison.Ordinal))
                .OrderBy(f => f.Path, StringComparer.Ordinal)
                .AsParallel()
                .AsOrdered()
                .Select(f => new SourceFile(
                    f.Path,
                    CSharpSyntaxTree
                        .ParseText(
                            File.ReadAllText(f.Full),
                            CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview)
                        )
                        .GetCompilationUnitRoot()
                )),
        ];
    }

    /// <summary>
    /// Fails when something breaks a rule without being a listed exception, and when a listed exception is not needed.
    /// </summary>
    /// <param name="rule">The rule, as the message of the failure.</param>
    /// <param name="found">What breaks the rule: a key to compare with the exceptions, and where it is.</param>
    /// <param name="exceptions">The exceptions, each with its reason.</param>
    private static void AssertOnlyExceptions(
        string rule,
        IEnumerable<(string Key, string Where)> found,
        Dictionary<string, string>? exceptions = null
    )
    {
        exceptions ??= [];
        var all = found.ToList();
        var problems = all.Where(f => !exceptions.ContainsKey(f.Key))
            .Select(f => f.Where)
            .Distinct()
            .Concat(
                exceptions
                    .Keys.Where(key => all.TrueForAll(f => f.Key != key))
                    .Select(key => $"'{key}' is listed as an exception, but is not one any more. Remove it from the list.")
            )
            .ToList();
        Assert.True(
            problems.Count == 0,
            $"{rule} See STANDARDS.md.{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", problems)}"
        );
    }

    /// <summary>
    /// A source file.
    /// </summary>
    /// <param name="Path">The path in its project, with forward slashes.</param>
    /// <param name="Syntax">The syntax.</param>
    private sealed record SourceFile(string Path, CompilationUnitSyntax Syntax)
    {
        /// <summary>
        /// Gets the name without folder and extension, such as <c>MySqlMethods.Indexes</c>.
        /// </summary>
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

        /// <summary>
        /// Gets the folder, which ends with a slash, or an empty text.
        /// </summary>
        public string Folder => Path[..(Path.LastIndexOf('/') + 1)];

        /// <summary>
        /// Gets the types that are not inside another type.
        /// </summary>
        public IEnumerable<MemberDeclarationSyntax> Types =>
            Syntax
                .DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                .Where(n => n is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
                .Cast<MemberDeclarationSyntax>();

        /// <summary>
        /// Gets the place of a part of the file, which a terminal can open.
        /// </summary>
        /// <param name="node">The part.</param>
        /// <returns>The path and the line.</returns>
        public string At(SyntaxNode node) => $"{Path}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}";
    }
}
