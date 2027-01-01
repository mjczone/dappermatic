using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MJCZone.DapperMatic.Tests.Conventions;

public partial class ConventionTests
{
    private const string TestProviders = "MariaDb|MySql|PostgreSql|SQLite|SqlServer";

    [Fact]
    public void A_library_file_has_one_type_and_its_name()
    {
        var found =
            from file in LibraryFiles.Value
            let types = file.Types.ToList()
            where types.Count > 0
            let names = types.Select(NameOf).Distinct().ToList()
            where names.Count > 1 || names[0] != ClassOf(file)
            select (file.Path, $"{file.Path} has {string.Join(", ", names)}");

        AssertOnlyExceptions("A file has one type, and the name of that type.", found);
    }

    [Fact]
    public void A_file_with_a_category_has_a_part_of_its_class()
    {
        var found =
            from file in LibraryFiles.Value.Concat(TestFiles.Value)
            where file.Name.Contains('.')
            from type in file.Types.OfType<TypeDeclarationSyntax>().Take(1)
            where !type.Modifiers.Any(SyntaxKind.PartialKeyword) || type.Identifier.Text != ClassOf(file)
            select (file.Path, $"{file.Path} starts with {type.Identifier.Text}");

        AssertOnlyExceptions("A file {Class}.{Category}.cs has a part of the partial class {Class}.", found);
    }

    [Fact]
    public void A_test_file_of_one_provider_is_a_part_of_the_class_of_that_provider()
    {
        var found =
            from file in TestFiles.Value
            let pattern = file.Folder switch
            {
                "ProviderDDLTests/" => $@"^({TestProviders})DatabaseMethodsTests(\.[A-Z][A-Za-z]+)?$",
                "ProviderDMLTests/" => $"^({TestProviders})DapperMaticDmlTests$",
                _ => null,
            }
            where pattern is not null && !Regex.IsMatch(file.Name, pattern)
            select (file.Path, file.Path);

        AssertOnlyExceptions(
            "Tests of one provider are in ProviderDDLTests/{Provider}DatabaseMethodsTests.{Category}.cs or"
                + " ProviderDMLTests/{Provider}DapperMaticDmlTests.cs.",
            found,
            new()
            {
                ["ProviderDDLTests/SQLite_MS_DatabaseMethodsTests.cs"] = "the second driver of SQLite, which shares the tests of the first",
            }
        );
    }

    [Fact]
    public void A_type_handler_is_in_the_folder_of_the_handlers()
    {
        var found =
            from file in LibraryFiles.Value
            where file.Folder != "TypeMapping/Handlers/"
            from type in file.Syntax.DescendantNodes().OfType<ClassDeclarationSyntax>()
            where
                type.Identifier.Text.EndsWith("TypeHandler", StringComparison.Ordinal)
                || type.BaseList?.Types.Any(t => t.Type.ToString().Contains("TypeHandler", StringComparison.Ordinal)) == true
            select (type.Identifier.Text, $"{file.At(type)} {type.Identifier.Text}");

        AssertOnlyExceptions("A type handler is in TypeMapping/Handlers, one in each file.", found);
    }

    [Fact]
    public void There_is_one_package_that_needs_only_Dapper()
    {
        var projects = Directory
            .EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .ToList();
        var project = Assert.Single(projects);
        var packages = Regex
            .Matches(File.ReadAllText(project), "<PackageReference[^>]*Include=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value);

        Assert.Equal(["Dapper"], packages);
    }

    // DbConnectionExtensions_ViewMethods.cs and DmMigratorExtensions_PostgreSql.cs have a part of an extension class
    private static string ClassOf(SourceFile file)
    {
        var name = file.Name.Split('.')[0];
        return Regex.Match(name, @"^(\w+Extensions)_\w+$") is { Success: true } match ? match.Groups[1].Value : name;
    }

    private static string NameOf(MemberDeclarationSyntax type) =>
        type switch
        {
            BaseTypeDeclarationSyntax t => t.Identifier.Text,
            DelegateDeclarationSyntax d => d.Identifier.Text,
            _ => type.ToString(),
        };
}
