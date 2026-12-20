using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Klinkby.Booqr.Infrastructure.Generators;

[Generator]
[ExcludeFromCodeCoverage]
public sealed class QueryFieldsGenerator : IIncrementalGenerator
{
    private const string Namespace = "Klinkby.Booqr.Infrastructure.Repositories";
    private const string AttributeClassName = "QueryFieldsAttribute";
    private const string AttributeFullName = $"{Namespace}.{AttributeClassName}";
    private const string GeneratorVersion = "2.0.0";

    private static readonly DiagnosticDescriptor EmptyFieldsRule = new(
        id: "BQG001",
        title: "QueryFields attribute has no fields",
        messageFormat: "The QueryFields attribute on '{0}' specifies no fields; no query constants will be generated",
        category: "SourceGenerator",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private const string AttributeSource = $$"""
        using System;
        using System.CodeDom.Compiler;

        namespace {{Namespace}}
        {
            [GeneratedCode("{{Namespace}}.Generators", "{{GeneratorVersion}}")]
            [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
            public sealed class {{AttributeClassName}}(params string[] fields) : Attribute
            {
                public string[] Fields { get; } = fields;
            }
        }
        """;

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(ctx =>
            ctx.AddSource($"{AttributeClassName}.g.cs", AttributeSource));

        IncrementalValuesProvider<QueryFieldsModel> models = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeFullName,
                static (node, _) => node is ClassDeclarationSyntax { AttributeLists.Count: > 0 },
                static (ctx, _) => ExtractModel(ctx));

        context.RegisterImplementationSourceOutput(models, GenerateClass);
    }

    private static QueryFieldsModel ExtractModel(GeneratorAttributeSyntaxContext ctx)
    {
        var classDecl = (ClassDeclarationSyntax)ctx.TargetNode;
        string className = classDecl.Identifier.Text;

        var sb = new StringBuilder(64);
        foreach (AttributeData attr in ctx.Attributes)
        {
            if (attr.AttributeClass?.MetadataName == AttributeClassName)
            {
                ImmutableArray<TypedConstant> values = attr.ConstructorArguments[0].Values;
                for (int i = 0; i < values.Length; i++)
                {
                    if (i > 0)
                    {
                        sb.Append('\n');
                    }
                    sb.Append((string)(values[i].Value ?? string.Empty));
                }
                break;
            }
        }

        return new QueryFieldsModel(className, sb.ToString());
    }

    private static void GenerateClass(SourceProductionContext ctx, QueryFieldsModel model)
    {
        string[] fields = model.Fields.Length == 0 ? [] : model.Fields.Split('\n');
        if (fields.Length == 0)
        {
            ctx.ReportDiagnostic(Diagnostic.Create(EmptyFieldsRule, null, model.ClassName));
            return;
        }

        var commaSeparated = new StringBuilder(64);
        var parametersCommaSeparated = new StringBuilder(64);
        var parametersAssignment = new StringBuilder(128);
        var coalesceAssignment = new StringBuilder(192);
        var coalesceValues = new StringBuilder(128);

        for (int i = 0; i < fields.Length; i++)
        {
            string field = fields[i];
            if (i > 0)
            {
                commaSeparated.Append(',');
                parametersCommaSeparated.Append(",@");
                parametersAssignment.Append(',');
                coalesceAssignment.Append(',');
                coalesceValues.Append(',');
            }
            commaSeparated.Append(field);
            parametersCommaSeparated.Append('@').Append(field);
            parametersAssignment.Append(field).Append("=@").Append(field);
            coalesceAssignment.Append(field).Append(" = COALESCE(@").Append(field).Append(',').Append(field).Append(')');
            coalesceValues.Append("COALESCE(@").Append(field).Append(',').Append(field).Append(')');
        }

        var generatedCode = $$"""
            namespace {{Namespace}}
            {
                partial class {{model.ClassName}} {
                    private const string CommaSeparated = "{{commaSeparated}}";
                    private const string ParametersCommaSeparated = "{{parametersCommaSeparated}}";
                    private const string ParametersAssignment = "{{parametersAssignment}}";
                    private const string CoalesceParametersAssignment = "{{coalesceAssignment}}";
                    private const string CoalesceValues = "{{coalesceValues}}";

                    private const string GetAllQuery = $"SELECT id,{CommaSeparated},created,modified,deleted FROM {TableName} WHERE deleted IS NULL LIMIT @Num OFFSET @Start";
                    private const string GetByIdQuery = $"SELECT id,{CommaSeparated},created,modified,deleted FROM {TableName} WHERE deleted IS NULL AND id=@Id";
                    private const string InsertQuery = $"INSERT INTO {TableName} ({CommaSeparated},created,modified,deleted) VALUES ({ParametersCommaSeparated},@Created,@Modified,@Deleted) RETURNING id";
                    private const string UpdateQuery = $"UPDATE {TableName} SET {ParametersAssignment},modified=@Modified WHERE deleted IS NULL AND id=@Id AND (@Version IS NULL OR modified = @Version)";
                    private const string PatchQuery = $"UPDATE {TableName} SET {CoalesceParametersAssignment},modified = @Modified WHERE deleted IS NULL AND ID=@Id AND (@Version IS NULL OR modified=@Version)";
                    private const string DeleteQuery = $"UPDATE {TableName} SET deleted=@Now WHERE id=@Id AND deleted IS NULL";
                    private const string UndeleteQuery = $"UPDATE {TableName} SET deleted=NULL WHERE id=@Id AND deleted IS NOT NULL";
                }
            }
            """;
        ctx.AddSource($"{model.ClassName}.g.cs", generatedCode);
    }

    private readonly record struct QueryFieldsModel(
        string ClassName,
        string Fields);
}
