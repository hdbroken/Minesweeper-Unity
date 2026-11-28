---
name: csharp-microsoft-style
description: Apply and verify Microsoft's C# coding conventions and repository .editorconfig while writing Unity C#.
---
# Microsoft C# conventions for Unity

## Normative references
- https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
- https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/identifier-names
- https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/naming-rules

These are Microsoft sample/documentation conventions, not a universal mandatory standard. Existing repo `.editorconfig` and Unity-version restrictions take precedence if they conflict; explain discrepancies.

## Rules
1. Use four spaces; Allman braces; one statement per line. Prefer explicit readable logic and avoid excessive nesting.
2. PascalCase types, namespaces, properties, methods and constants; `I` prefix for interfaces; camelCase parameters and locals; `_camelCase` for private instance fields. Names are descriptive.
3. C# built-in type keywords (`string`, `int`, `bool`) instead of framework aliases. Use `var` only where type is evident.
4. Include braces for control flow, organize `using` directives consistently, use nullable/modern language features only when the Unity C# version supports them.
5. Comment *why* when non-obvious; use XML documentation for meaningful public-facing APIs where appropriate. Avoid boilerplate summaries for self-explanatory private methods.
6. Prefer `private [SerializeField]` over public Unity fields intended for Inspector exposure. For renames, preserve Unity serialization with `FormerlySerializedAs` as appropriate.
7. Use errors and exceptions precisely; don't swallow exceptions. Do not use broad exception catches without recovery logic.
8. Add/modify the repository's `.editorconfig` with approval if required; run formatting/analyzers if supported by actual toolchain. Don't run `dotnet format` blindly against unsupported Unity-only projects.

## Checks
- Read existing style before edits.
- Identify style drift in changed C# only, not blanket reformat.
- Validate C# compilation with available Unity tooling; document what was not executed.
