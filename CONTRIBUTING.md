# Contributing to Haus

## Prerequisites

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), the version `global.json` pins.

## Build and test

```bash
dotnet build
dotnet run --project src/Haus -- <command> [options]
dotnet csharpier format .
```

## Repository layout

`Haus.slnx` contains two projects under `src/`:

- `src/Haus/`: CLI entry point (`Program.cs`), OAuth2 login and token storage
(`Auth/`), commands grouped by Home Assistant domain (`Commands/`), and output
formatting (`Output/`).
- `src/Haus.HassClient/`: Home Assistant REST and WebSocket client exposed
through `IHassClient`.

Other files:

- `docs/`: Command reference and demo media.
- `.claude/skills/haus/SKILL.md`: Source for the Claude Code skill embedded
into the `Haus` assembly at build time.

## Adding or changing commands

Commands inherit `HausCommand<TSettings>` (or `AsyncCommand<TSettings>` when
authentication is not required) with a nested `Settings` class, and call Home
Assistant through `IHassClient`.

Every command writes data to stdout through `OutputHelper.WriteResult` so it
supports human-readable default output, `--porcelain` tab-separated text, and
`--json`. Errors go to stderr.

When you add or change a command, update [docs/commands.md](docs/commands.md)
and `.claude/skills/haus/SKILL.md` so the documentation and embedded skill stay
accurate.

## Releases

Publishing a GitHub Release runs `.github/workflows/publish.yaml`. The workflow
publishes self-contained single-file binaries for `linux-x64` (packaged as
`.tar.gz`) and `win-x64` (packaged as `.zip` plus a standalone `haus.exe`) and
attaches them to the release.

## Pull requests

Fork the repository, make your changes on a branch, verify `dotnet build`
and `dotnet csharpier format .`, then open a pull request.
