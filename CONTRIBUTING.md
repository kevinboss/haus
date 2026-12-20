# Contributing

## Prerequisites

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), the version `global.json` pins.

## Building and testing

```bash
dotnet build
dotnet run --project src/Haus -- <command> [options]
dotnet test --project tests/Haus.Tests
dotnet test --project tests/Haus.IntegrationTests
dotnet csharpier format .
```

`tests/Haus.Tests` covers what runs without Home Assistant: the REST client's requests and error handling against a fake HTTP handler, JSON models, command settings validation, automation summaries and the porcelain and JSON output.

`tests/Haus.IntegrationTests` runs the `haus` build as a process against a real Home Assistant.
It needs Docker.
[Testcontainers](https://dotnet.testcontainers.org/) starts one container for the whole run from the image in `tests/Haus.IntegrationTests/Dockerfile` with the configuration in `tests/Haus.IntegrationTests/hass-config/`.
The test fixture then onboards a test user.
The `demo` and `kitchen_sink` integrations give that Home Assistant instance entities, options flows and repairs.

When you change a command that calls Home Assistant, add a test there for what the change does.

## Adding or changing commands

Commands inherit `HausCommand<TSettings>` (or `CliCommand<TSettings>` when
authentication is not required) with a nested `Settings` record, and call Home
Assistant through `IHassClient`.
Each declares its options and arguments as System.CommandLine `Option<T>` and
`Argument<T>` fields, and a static `Define` that names the command and binds its
settings.
Add the command to the tree in `src/Haus/CommandTree.cs`.

Every command writes data to stdout through `OutputHelper.WriteResult` so it
supports human-readable default output, `--porcelain` tab-separated text, and
`--json`. Errors go to stderr.

When you add or change a command, update [docs/commands.md](docs/commands.md)
and `.claude/skills/haus/SKILL.md` so the documentation and embedded skill stay
accurate.

## Repository layout

`Haus.slnx` contains two projects under `src/` and their tests:

- `src/Haus/`: CLI entry point (`Program.cs`), the command tree
(`CommandTree.cs`), OAuth2 login and token storage (`Auth/`), commands grouped
by Home Assistant domain (`Commands/`), and output formatting (`Output/`).
- `src/Haus.HassClient/`: Home Assistant REST and WebSocket client exposed
through `IHassClient`.
- `tests/Haus.Tests/`: xUnit tests for both projects.
- `tests/Haus.IntegrationTests/`: tests that run `haus` against Home Assistant in a container.

Other files:

- `docs/`: Command reference and demo media.
- `.claude/skills/haus/SKILL.md`: Source for the Claude Code skill embedded
into the `Haus` assembly at build time.

## Releases

Publishing a GitHub release runs `.github/workflows/publish.yaml`.
It runs the checks of `ci.yml` first.
Then it builds self-contained single-file binaries for `linux-x64` (a `.tar.gz`) and `win-x64` (a `.zip` and a standalone `haus.exe`), stamped with the version from the release tag.
It attaches those builds and a `SHA256SUMS` file to the release.
Once the builds are attached, `winget.yml` submits the Windows build to winget and `aur.yml` updates the `haus-bin` package in the AUR.
The Scoop manifest in the maple bucket picks up the new release by itself.

## Pull requests

Keep each pull request to one topic, and check your change against a Home Assistant instance before you open the pull request.
Enable the pre-commit hook once per clone with `git config core.hooksPath .githooks`: it formats the staged C# with CSharpier.
