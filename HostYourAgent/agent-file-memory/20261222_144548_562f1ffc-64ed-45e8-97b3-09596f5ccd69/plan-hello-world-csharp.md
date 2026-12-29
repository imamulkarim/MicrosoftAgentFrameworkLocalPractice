# Plan: C# console app printing "Hello, World!"

## Environment findings
- Shared workspace root is empty (no files, no existing project).
- No memory files exist yet.
- IMPORTANT: no shell/terminal tool is available in this session. `dotnet new`,
  `dotnet build`, `dotnet run` cannot be executed by me. I can only write files.
  -> Scaffold .csproj + Program.cs by hand, and tell the user the two commands
     to run locally to build/verify.

## Open questions for the user
1. Target framework: net10.0 (recommended, current LTS) vs net8.0 (older LTS).
2. Project name / output folder. Default proposal: HelloWorld/ at workspace root.

## Steps (after approval)
1. Create `HelloWorld/HelloWorld.csproj`:
   - Sdk="Microsoft.NET.Sdk", OutputType Exe, TargetFramework per answer,
     ImplicitUsings enable, Nullable enable.
2. Create `HelloWorld/Program.cs` with top-level statement:
   - Console.WriteLine("Hello, World!");
3. Report to user: files created, plus `dotnet run --project HelloWorld`
   to build and see the output (I cannot run it here).
4. Optionally add a .gitignore for bin/ obj/ if requested.

## Status
- Awaiting: answers to questions 1-2, then approval to switch to execute mode.
