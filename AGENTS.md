# AGENTS.md

Roslyn incremental source generator for **booqr** — emits SQL query string
constants at compile time for repository classes marked `[QueryFields]`.
Published to NuGet as `Klinkby.Booqr.Infrastructure.Generators`.

## What it does

For a `partial` repository class in namespace `Klinkby.Booqr.Infrastructure.Repositories`
annotated `[QueryFields("col1", "col2", ...)]` with a `private const string TableName`,
the generator emits constants: `CommaSeparated`, `ParametersCommaSeparated`,
`ParametersAssignment`, `CoalesceParametersAssignment`, `CoalesceValues`,
`GetAllQuery`, `GetByIdQuery`, `InsertQuery`, `UpdateQuery`, `PatchQuery`,
`DeleteQuery`, `UndeleteQuery`. Assumes `id`, `created`, `modified`, `deleted` columns.

## Layout

| Path | What |
| --- | --- |
| `src/Klinkby.Booqr.Infrastructure.Generators/QueryFieldsGenerator.cs` | The generator — single file, `IIncrementalGenerator` |
| `src/Klinkby.Booqr.Infrastructure.Generators/IsExternalInit.cs` | Polyfill for `init`/`record` on netstandard2.0 |
| `tests/Klinkby.Booqr.Infrastructure.Generators.Tests/` | xUnit v3 tests, run generator in-memory via `CSharpGeneratorDriver` |
| `Directory.Build.props` | LangVersion 14, Nullable, TreatWarningsAsErrors (Release), latest-all analyzers, reproducible builds |
| `Directory.Packages.props` | Central package versions |
| `global.json` | Pins .NET SDK 11 |

## Build & test

```bash
dotnet build
dotnet test
dotnet format --verify-no-changes   # CI enforces formatting
```

## House rules

- **netstandard2.0 target** — the generator must run inside the compiler; no newer runtime APIs.
- **No runtime dependencies** — `PrivateAssets="all"` on all package refs; the nupkg ships only the analyzer DLL.
- **Incremental** — use `IIncrementalGenerator` patterns; avoid per-compilation allocations in hot paths.
- **Diagnostic IDs** are prefixed `BQG` (e.g. `BQG001`). Add new ones to the README table.
- **Version bumps** touch three places: `PackageVersion` in the csproj, `GeneratorVersion` const in `QueryFieldsGenerator.cs`, and the README install snippet.
- **Release** is automated: push to `main` → CI packs and pushes to NuGet via trusted publishing (OIDC).

## License

AGPL-3.0 — see [LICENSE](LICENSE).
