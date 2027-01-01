using System.Data;
using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MJCZone.DapperMatic.Interfaces;

namespace MJCZone.DapperMatic.Tests.Conventions;

public partial class ConventionTests
{
    [Fact]
    public void Methods_that_create_or_rename_check_the_name()
    {
        var methods = (
            from file in LibraryFiles.Value
            where file.Folder.StartsWith("Providers/", StringComparison.Ordinal)
            from method in file.Syntax.DescendantNodes().OfType<MethodDeclarationSyntax>()
            where method.Body is not null || method.ExpressionBody is not null
            select (
                File: file,
                Method: method,
                Name: method.Identifier.Text,
                Calls: method.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(NameOfCall).ToHashSet()
            )
        ).ToList();

        // A method can leave the check to one that it calls: another overload, a Sql... method or a Require... method
        var checks = new HashSet<string> { "RequireSupportedName", "RequireSupportedNames", "RequireWritableName" };
        bool added;
        do
        {
            added = false;
            foreach (var method in methods.Where(m => CanCheck(m.Name) && m.Calls.Overlaps(checks)))
            {
                added |= checks.Add(method.Name);
            }
        } while (added);

        var found =
            from m in methods
            where IsCreateOrRename(m.Name) && !m.File.Name.Contains("ConnectionMethods", StringComparison.Ordinal)
            where !m.Calls.Overlaps(checks)
            select ($"{m.File.Name.Split('.')[0]}.{m.Name}", $"{m.File.At(m.Method)} {m.Name}");

        AssertOnlyExceptions(
            "A method that creates or renames something calls RequireSupportedName before it changes anything.",
            found,
            new()
            {
                ["DatabaseMethodsBase.CreateProviderObjectIfNotExistsAsync"] = "the default of a database without such objects, which throws",
                ["PostgreSqlMethods.CreateTypeIfNotExistsAsync"] = "private: gets the SQL, which checks the name, from its caller",
                ["MySqlMethods.CreateRoleIfNotExistsAsync"] = AnyName,
                ["MySqlMethods.RenameRoleIfExistsAsync"] = AnyName,
                ["MySqlMethods.CreateUserIfNotExistsAsync"] = AnyName,
                ["MySqlMethods.RenameUserIfExistsAsync"] = AnyName,
                ["PostgreSqlMethods.CreateRoleIfNotExistsAsync"] = AnyName,
                ["PostgreSqlMethods.RenameRoleIfExistsAsync"] = AnyName,
                ["PostgreSqlMethods.CreateExtensionIfNotExistsAsync"] = AnyName,
                ["SqlServerMethods.CreateLoginIfNotExistsAsync"] = AnyName,
                ["SqlServerMethods.RenameLoginIfExistsAsync"] = AnyName,
                ["SqlServerMethods.CreateRoleIfNotExistsAsync"] = AnyName,
                ["SqlServerMethods.RenameRoleIfExistsAsync"] = AnyName,
                ["SqlServerMethods.CreateUserIfNotExistsAsync"] = AnyName,
                ["SqlServerMethods.RenameUserIfExistsAsync"] = AnyName,
            }
        );
    }

    [Fact]
    public void Every_kind_of_object_has_the_standard_methods()
    {
        var found =
            from type in new[] { typeof(IDatabaseMethods) }.Concat(ProviderInterfaces)
            let own = NamesIn(type)
            let names = own.Union(NamesIn(typeof(IDatabaseMethods))).ToHashSet()
            from create in own.Where(n => n.StartsWith("Create", StringComparison.Ordinal))
            where create.EndsWith("IfNotExistsAsync", StringComparison.Ordinal)
            let kind = create["Create".Length..^"IfNotExistsAsync".Length]
            where !names.Contains($"Create{kind[..^1]}IfNotExistsAsync")
            // Not kinds of their own: what a provider adds to the migrator, and an ordinary view with an option
            where kind is not ("ProviderObject" or "SecurityInvokerView")
            let plural = kind.EndsWith('y') ? $"{kind[..^1]}ies" : kind.EndsWith("ex", StringComparison.Ordinal) ? $"{kind}es" : $"{kind}s"
            from method in new[]
            {
                $"Does{kind}ExistAsync",
                $"Get{kind}Async",
                $"Get{plural}Async",
                $"Get{kind}NamesAsync",
                $"Rename{kind}IfExistsAsync",
                $"Drop{kind}IfExistsAsync",
            }
            where !names.Contains(method)
            select (method, $"{type.Name} has {create}, but no {method}");

        AssertOnlyExceptions(
            "Every kind of database object has the standard methods: Does...Exist, Get, Get all, Get names, Create, Rename and Drop.",
            found,
            new()
            {
                ["GetPrimaryKeyConstraintsAsync"] = "a table has only one",
                ["GetPrimaryKeyConstraintNamesAsync"] = "a table has only one",
                ["RenamePrimaryKeyConstraintIfExistsAsync"] = "older: missing",
                ["RenameDefaultConstraintIfExistsAsync"] = "only SQL Server keeps the name of a default",
                ["GetSchemaAsync"] = "a schema has nothing but its name",
                ["GetSchemasAsync"] = "a schema has nothing but its name",
                ["RenameSchemaIfExistsAsync"] = "older: missing",
                ["RenameExtensionIfExistsAsync"] = "PostgreSQL cannot rename an extension",
            }
        );
    }

    [Fact]
    public void The_methods_on_a_connection_are_those_of_the_provider()
    {
        var found =
            from type in ProviderInterfaces
            let wrapper = type.Assembly.GetType(
                $"{type.Namespace}.{type.Name[1..].Replace("Methods", "ConnectionMethods", StringComparison.Ordinal)}",
                throwOnError: true
            )!
            let offered = wrapper.GetMethods().Select(Describe).ToHashSet()
            from method in type.GetMethods()
            where !offered.Contains(Describe(method))
            select ($"{type.Name}.{method.Name}", $"{wrapper.Name} has no {Describe(method)}");

        AssertOnlyExceptions(
            "db.PostgreSql(), db.SqlServer(), db.MySql() and db.Sqlite() have every method of the interface, with the same parameters.",
            found
        );
    }

    // These names are written with quotes, exactly as they are given
    private const string AnyName = "can have any name, because the server can have it already";

    private static HashSet<string> NamesIn(Type type) =>
        [.. type.GetInterfaces().Append(type).SelectMany(i => i.GetMethods()).Select(m => m.Name)];

    private static List<Type> ProviderInterfaces =>
        [
            .. typeof(IDatabaseMethods).Assembly.GetTypes()
                .Where(t => t.IsInterface && Databases.Any(d => t.Name == $"I{d}Methods")),
        ];

    private static string Describe(MethodInfo method) =>
        $"{method.Name}({string.Join(", ", method.GetParameters().Where(p => p.ParameterType != typeof(IDbConnection)).Select(p => $"{p.ParameterType.Name} {p.Name}"))})";

    private static bool CanCheck(string name) =>
        new[] { "Create", "Rename", "Sql", "Require" }.Any(start => name.StartsWith(start, StringComparison.Ordinal))
        || name.EndsWith("Statements", StringComparison.Ordinal);

    private static bool IsCreateOrRename(string name) =>
        (name.StartsWith("Create", StringComparison.Ordinal) && name.EndsWith("IfNotExistsAsync", StringComparison.Ordinal))
        || (name.StartsWith("Rename", StringComparison.Ordinal) && name.EndsWith("IfExistsAsync", StringComparison.Ordinal));

    private static string NameOfCall(InvocationExpressionSyntax call) =>
        call.Expression switch
        {
            MemberAccessExpressionSyntax m => m.Name.Identifier.Text,
            SimpleNameSyntax n => n.Identifier.Text,
            _ => string.Empty,
        };
}
