# FlightGuide development guidelines

FlightGuide is a voice tour guide for Microsoft Flight Simulator 2024, written in C# on .NET 10 for Windows.
`README.md` says what it does and how to build it. These guidelines apply to all changes, whether written by people or by AI assistants.

## Commands

Run these from the root of the repository.

| Task | Command |
|---|---|
| Build | `dotnet build` |
| Run all tests | `dotnet test` |
| Publish the app to `artifacts\publish` | `powershell -ExecutionPolicy Bypass -File tools\publish.ps1` |
| Create the release zip in `artifacts\release` | `powershell -ExecutionPolicy Bypass -File tools\make-release.ps1` |

## Repository layout

| Folder | Contents |
|---|---|
| `src\` | The projects, and `ToolbarPanel\` (the toolbar windows in the simulator) |
| `tests\` | The tests, in folders that follow `src\` |
| `lib\` | `SimConnect.dll` and `espeak-ng\`, as their makers released them |
| `tools\` | Build and release scripts |
| `packaging\` | Readme and licences for the release zip, and the licences of the data files |
| `artifacts\` | Build output, not in git |
| `data\` | Databases, speech models and settings, not in git |

## Architecture

FlightGuide uses a hexagonal architecture (ports and adapters). `ArchitectureTests.cs` enforces the boundaries
with ArchUnitNET. When a rule fails, its message says what is wrong and what to do instead. Fix the code, do not weaken the rule.

- **`FlightGuide.Core`** contains the domain logic. It references only the .NET base class library and never accesses files,
  the network, a database or the system clock directly.
  - `Domain\`: pure logic and records. It does not use services or ports.
  - `Services\`: the application's use cases. Its folders do not depend on each other in circles; `AllowedServices` in
    `ArchitectureTests.cs` lists which folder may use which. A new folder must be added there.
  - `Ports\In\`: the interfaces that drive the core. `Ports\Out\`: what the core needs, in the core's own terms. Ports do
    not use services.
- **`FlightGuide`** is the desktop app. It contains the adapters, with one folder per external system (`Sim`, `Speech`,
  `Data`, `Web`, ...). Adapters do not depend on each other. Driving adapters call the core through its services or inbound
  ports, never through the outbound ports. Dependencies are wired in `Program.cs`.
- **`FlightGuide.ClaudeTools`** provides the tools for Claude Desktop. From the core it uses only the tool texts and routes.
- **`FlightGuide.Builds`** builds the downloadable data files. It is for maintainers and is not part of the release.

Do not add projects without discussing it first. Add an interface only for an external dependency or where a test needs a
substitute.

## Coding guidelines

- Choose the simplest solution that meets the current requirement (KISS, YAGNI).
- Keep behaviour deterministic: the same input always gives the same result. Avoid heuristics that can give varying results.
- Write methods that read from top to bottom. Prefer early returns to nesting, and avoid complex LINQ chains and generics.
- Use descriptive names from the domain. Avoid abbreviations and generic names such as `Manager`, `Helper` or `Util`.
- Replace magic numbers with a named constant, a setting with a default, or a data file such as `Data\fame.json`.
- Keep functions small, with one responsibility and one level of abstraction.
- Split a class that has two responsibilities. Do not add classes that only forward calls.
- Remove duplication when the code serves the same purpose, not when it only looks similar.
- Before writing a helper, check whether a shared one already exists.
- Use comments to explain why, not what. Do not commit commented-out code or TODOs.

## Before completing a change

1. Clean up the code you changed, and only that code.
2. Remove anything the change made unused: code, settings, files, tests and comments.
3. Run `dotnet test`. All tests must pass without new warnings.
4. Commit the clean-up separately from the change itself. A clean-up must not change behaviour.

Never update golden files or test expectations just to make a failing test pass.
