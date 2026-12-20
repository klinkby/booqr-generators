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

        Assert.Contains("private const string GetAllQuery", generated, StringComparison.Ordinal);
        Assert.Contains("private const string GetByIdQuery", generated, StringComparison.Ordinal);
        Assert.Contains("private const string InsertQuery", generated, StringComparison.Ordinal);
        Assert.Contains("private const string UpdateQuery", generated, StringComparison.Ordinal);
        Assert.Contains("private const string PatchQuery", generated, StringComparison.Ordinal);
        Assert.Contains("private const string DeleteQuery", generated, StringComparison.Ordinal);
        Assert.Contains("private const string UndeleteQuery", generated, StringComparison.Ordinal);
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

        Assert.Contains("customerid,serviceid,notes", generated, StringComparison.Ordinal);
        Assert.Contains("@customerid", generated, StringComparison.Ordinal);
        Assert.Contains("@serviceid", generated, StringComparison.Ordinal);
        Assert.Contains("@notes", generated, StringComparison.Ordinal);
        Assert.Contains("customerid=@customerid,serviceid=@serviceid,notes=@notes", generated, StringComparison.Ordinal);
        Assert.Contains("customerid = COALESCE(@customerid,customerid)", generated, StringComparison.Ordinal);
        Assert.Contains("COALESCE(@customerid,customerid),COALESCE(@serviceid,serviceid),COALESCE(@notes,notes)", generated, StringComparison.Ordinal);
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

        Assert.Contains("SELECT id,{CommaSeparated},created,modified,deleted FROM {TableName}", generated, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO {TableName} ({CommaSeparated},created,modified,deleted) VALUES ({ParametersCommaSeparated},@Created,@Modified,@Deleted) RETURNING id", generated, StringComparison.Ordinal);
        Assert.Contains("UPDATE {TableName} SET {ParametersAssignment},modified=@Modified", generated, StringComparison.Ordinal);
        Assert.Contains("UPDATE {TableName} SET {CoalesceParametersAssignment},modified = @Modified", generated, StringComparison.Ordinal);
        Assert.Contains("UPDATE {TableName} SET deleted=@Now WHERE id=@Id AND deleted IS NULL", generated, StringComparison.Ordinal);
        Assert.Contains("UPDATE {TableName} SET deleted=NULL WHERE id=@Id AND deleted IS NOT NULL", generated, StringComparison.Ordinal);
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

        Assert.Contains("= \"name\"", generated, StringComparison.Ordinal);
        Assert.Contains("= \"@name\"", generated, StringComparison.Ordinal);
        Assert.Contains("name=@name", generated, StringComparison.Ordinal);
        Assert.DoesNotContain(",,", generated, StringComparison.Ordinal);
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
        Assert.Contains("EmptyRepository", diagnostic.GetMessage(), StringComparison.Ordinal);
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

        Assert.Contains("public string[] Fields { get; } = fields;", attributeSource, StringComparison.Ordinal);
        Assert.DoesNotContain("public string[] Fields = fields;", attributeSource, StringComparison.Ordinal);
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
        GeneratorRunResult runResult = Assert.Single(result.Results);
        GeneratedSourceResult generated = Assert.Single(
            runResult.GeneratedSources,
            s => s.HintName == hintName);
        return generated.SourceText.ToString();
    }

    private static MetadataReference[] GetReferenceAssemblies()
    {
        string trustedPlatformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return trustedPlatformAssemblies
            .Split(Path.PathSeparator)
            .Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToArray();
    }
}
