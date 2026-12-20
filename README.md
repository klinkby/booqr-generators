# Klinkby.Booqr.Infrastructure.Generators

![Generator](generator.png)

A Roslyn incremental source generator for the Booqr project. For a `partial` repository class marked with
`[QueryFields("col1", "col2", ...)]` that declares `private const string TableName`, it emits SQL string
constants for the common CRUD queries, so they are built at compile time.

## Install

```xml
<PackageReference Include="Klinkby.Booqr.Infrastructure.Generators" Version="2.0.0" PrivateAssets="all" />
```

## Usage

The generator injects `QueryFieldsAttribute` into the `Klinkby.Booqr.Infrastructure.Repositories` namespace;
the repository class must be declared in that same namespace.

```csharp
namespace Klinkby.Booqr.Infrastructure.Repositories;

[QueryFields("name", "description")]
internal sealed partial class ServiceRepository
{
    private const string TableName = "services";
}
```

## Generated constants

`CommaSeparated`, `ParametersCommaSeparated`, `ParametersAssignment`, `CoalesceParametersAssignment`,
`CoalesceValues`, `GetAllQuery`, `GetByIdQuery`, `InsertQuery`, `UpdateQuery`, `PatchQuery`, `DeleteQuery`
and `UndeleteQuery`. The queries assume `id`, `created`, `modified` and `deleted` columns.

## Diagnostics

| Id       | Severity | Meaning                                                    |
|----------|----------|------------------------------------------------------------|
| `BQG001` | Warning  | `[QueryFields]` has no fields; no constants are generated. |

## Build and test

```sh
dotnet build
dotnet test
```

Releases are published to NuGet.org from `main` via trusted publishing.

## License

MIT, see [LICENSE](LICENSE).
