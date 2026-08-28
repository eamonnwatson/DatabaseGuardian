# DatabaseGuardian - AI Agent Instructions

## Project Overview
DatabaseGuardian is a .NET 10 library project. This is an early-stage codebase with core infrastructure established but minimal implementation.

## Project Structure
```
DatabaseGuardian/
├── src/
│   └── DatabaseGuardian.Core/    # Main library project
├── .editorconfig                   # Comprehensive C# style rules
├── Directory.Packages.props        # Central package management (enabled)
└── DatabaseGuardian.slnx         # Solution file
```

## Technology Stack
- **Target Framework**: .NET 10
- **Language**: C# with implicit usings and nullable reference types enabled
- **Package Management**: Central Package Management via `Directory.Packages.props`

## Code Style & Conventions

### Critical Style Rules (enforced via .editorconfig)
- **File-scoped namespaces**: Use `namespace DatabaseGuardian.Core;` not blocks
- **Top-level statements**: Preferred for entry points
- **Primary constructors**: Preferred for simple classes
- **var usage**: Use `var` everywhere (built-in types, apparent types, and elsewhere)
- **Expression-bodied members**: Use for properties, accessors, indexers, lambdas (not methods or constructors)
- **Pattern matching**: Prefer pattern matching over `is` with cast and `as` with null check
- **Collection expressions**: Prefer collection expressions when types loosely match
- **Braces**: Only required for multi-line blocks (`csharp_prefer_braces = when_multiline`)
- **Simple using**: Prefer `using var` declarations over blocks
- **Accessibility default**: Use `internal` for all types unless they are intentionally accessed by another project
- **Field names**: Must not start with an underscore prefix

### Naming Conventions
- Interfaces: Must start with `I` (warning severity)
- Types: PascalCase (warning severity)
- Members: PascalCase (warning severity)
- No `this.` qualification unless required

### Null Safety
- Nullable reference types are enabled - always handle null properly
- Prefer `?.` null propagation and null coalescing
- Use `is null` checks over `ReferenceEquals`
- Do not return nullable payload types inside `Result<T>`; prefer non-null `Result` payloads with explicit error/status signaling instead.

### Code Quality
- **CA1822**: Members that don't access instance state should be marked static (warning)
- Readonly fields preferred where applicable
- Unused parameters flagged (silent severity)

## Logging
- Use `Microsoft.Extensions.Logging` for application instrumentation.
- Keep `ILogger` dependencies non-nullable.
- Focus debug/info logs on major decision points and external calls.

## Build & Development

### Adding Packages
When adding NuGet packages:
1. Add version to `Directory.Packages.props` in `<ItemGroup>`:
   ```xml
   <PackageVersion Include="PackageName" Version="x.y.z" />
   ```
2. Reference in project without version:
   ```xml
   <PackageReference Include="PackageName" />
   ```

### Project Configuration
- Projects use SDK-style format
- `ImplicitUsings` enabled - common namespaces auto-imported
- `Nullable` enabled - null reference analysis active

## Important Notes
- This codebase targets bleeding-edge .NET 10 - use latest C# 13 features
- Namespace structure should match folder structure (enforced by `dotnet_style_namespace_match_folder = true`)
- Usings go outside namespace, no separation of System directives
- Prefer modern C# idioms: records, switch expressions, range operators, UTF-8 literals

## Commit Messages
- Use natural language for commit messages to enhance clarity and understanding of changes.
