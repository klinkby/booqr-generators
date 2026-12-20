using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Klinkby.Booqr.Infrastructure.Generators.Tests;

public sealed class QueryFieldsGeneratorTests
{
    [Fact]
    public void GIVEN_ClassWithQueryFieldsAttribute_WHEN_Generated_THEN_AllQueryConstantsPresent()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            [QueryFields("customerid", "serviceid", "notes")]
            internal sealed partial class BookingRepository
            {
                private const string TableName = "bookings";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);
        string generated = GetGeneratedSource(result, "BookingRepository.g.cs");

        Assert.Contains("private const string GetAllQuery", generated);
        Assert.Contains("private const string GetByIdQuery", generated);
        Assert.Contains("private const string InsertQuery", generated);
        Assert.Contains("private const string UpdateQuery", generated);
        Assert.Contains("private const string PatchQuery", generated);
        Assert.Contains("private const string DeleteQuery", generated);
        Assert.Contains("private const string UndeleteQuery", generated);
    }

    [Fact]
    public void GIVEN_ClassWithQueryFieldsAttribute_WHEN_Generated_THEN_FieldNamesInterpolatedCorrectly()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            [QueryFields("customerid", "serviceid", "notes")]
            internal sealed partial class BookingRepository
            {
                private const string TableName = "bookings";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);
        string generated = GetGeneratedSource(result, "BookingRepository.g.cs");

        Assert.Contains("\"customerid,serviceid,notes\"", generated);
        Assert.Contains("\"@customerid,@serviceid,@notes\"", generated);
        Assert.Contains("customerid=@customerid,serviceid=@serviceid,notes=@notes", generated);
        Assert.Contains("customerid = COALESCE(@customerid,customerid)", generated);
        Assert.Contains("COALESCE(@customerid,customerid),COALESCE(@serviceid,serviceid),COALESCE(@notes,notes)", generated);
    }

    [Fact]
    public void GIVEN_ClassWithQueryFieldsAttribute_WHEN_Generated_THEN_SqlQueriesContainCorrectTableAndFields()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            [QueryFields("customerid", "serviceid", "notes")]
            internal sealed partial class BookingRepository
            {
                private const string TableName = "bookings";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);
        string generated = GetGeneratedSource(result, "BookingRepository.g.cs");

        Assert.Contains("SELECT id,customerid,serviceid,notes,created,modified,deleted FROM bookings", generated);
        Assert.Contains("INSERT INTO bookings (customerid,serviceid,notes,created,modified,deleted)", generated);
        Assert.Contains("UPDATE bookings SET customerid=@customerid,serviceid=@serviceid,notes=@notes,modified=@Modified", generated);
        Assert.Contains("UPDATE bookings SET customerid = COALESCE(@customerid,customerid),serviceid = COALESCE(@serviceid,serviceid),notes = COALESCE(@notes,notes),modified = @Modified", generated);
        Assert.Contains("UPDATE bookings SET deleted=@Now WHERE id=@Id AND deleted IS NULL", generated);
        Assert.Contains("UPDATE bookings SET deleted=NULL WHERE id=@Id AND deleted IS NOT NULL", generated);
    }

    [Fact]
    public void GIVEN_ClassWithSingleField_WHEN_Generated_THEN_NoTrailingCommas()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            [QueryFields("name")]
            internal sealed partial class ServiceRepository
            {
                private const string TableName = "services";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);
        string generated = GetGeneratedSource(result, "ServiceRepository.g.cs");

        Assert.Contains("\"name\"", generated);
        Assert.Contains("\"@name\"", generated);
        Assert.Contains("name=@name", generated);
        Assert.DoesNotContain(",,", generated);
    }

    [Fact]
    public void GIVEN_ClassWithEmptyQueryFieldsAttribute_WHEN_Generated_THEN_ReportsWarningDiagnostic()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            [QueryFields()]
            internal sealed partial class EmptyRepository
            {
                private const string TableName = "empty";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("BQG001", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("EmptyRepository", diagnostic.GetMessage());
    }

    [Fact]
    public void GIVEN_NoQueryFieldsAttribute_WHEN_Run_THEN_OnlyAttributeSourceGenerated()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            internal sealed partial class NoAttributeRepository
            {
                private const string TableName = "none";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);

        Assert.Single(result.GeneratedTrees);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void GIVEN_QueryFieldsAttribute_WHEN_Generated_THEN_AttributeSourceHasReadOnlyProperty()
    {
        const string source = """
            namespace Klinkby.Booqr.Infrastructure.Repositories;

            [QueryFields("a")]
            internal sealed partial class TestRepository
            {
                private const string TableName = "test";
            }
            """;

        GeneratorDriverRunResult result = RunGenerator(source);
        string attributeSource = GetGeneratedSource(result, "QueryFieldsAttribute.g.cs");

        Assert.Contains("public string[] Fields { get; } = fields;", attributeSource);
        Assert.DoesNotContain("public string[] Fields = fields;", attributeSource);
    }

    private static GeneratorDriverRunResult RunGenerator(string source)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source);
        CSharpCompilation compilation = CSharpCompilation.Create(
            "TestAssembly",
            [syntaxTree],
            GetReferenceAssemblies(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        QueryFieldsGenerator generator = new();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out Compilation _,
            out ImmutableArray<Diagnostic> _);

        return driver.GetRunResult();
    }

    private static string GetGeneratedSource(GeneratorDriverRunResult result, string hintName)
    {
        GeneratedSyntaxResult generated = Assert.Single(
            result.GeneratedTrees,
            t => t.FilePath.EndsWith(hintName, StringComparison.Ordinal));
        return generated.GetText().ToString();
    }

    private static ReferenceMetadata[] GetReferenceAssemblies()
    {
        string trustedPlatformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return trustedPlatformAssemblies
            .Split(Path.PathSeparator)
            .Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Select(p => (ReferenceMetadata)MetadataReference.CreateFromFile(p))
            .ToArray();
    }
}
