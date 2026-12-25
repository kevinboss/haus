# Haus — Home Assistant CLI

A command-line interface for Home Assistant built on .NET 11. Licensed GPL-3.0.

## Build & Run

```bash
dotnet build
dotnet run --project src/Haus -- <command> [options]
dotnet csharpier format .
```

## Tech Stack

- **Runtime**: .NET 11 (C# 15)
- **CLI**: `System.CommandLine` (parsing, help, shell completion) + `Spectre.Console` (output, prompts)
- **HA Communication**: in-house `Haus.HassClient` library. `IHassClient` groups the API by topic and hides whether a call goes over REST (`IHassApiClient`) or WebSocket (`IHassWebSocketClient`). No third-party HA SDK.
- **Serialization**: `System.Text.Json`
- **DI**: `Microsoft.Extensions.DependencyInjection`
- **Testing**: xUnit v3 on Microsoft.Testing.Platform in `tests/Haus.Tests` (`dotnet test --project tests/Haus.Tests`). It covers logic that runs without Home Assistant, with the REST client behind a fake `HttpMessageHandler`. `tests/Haus.IntegrationTests` runs the `haus` build as a process against Home Assistant in a Testcontainers container. Run it with `dotnet test --project tests/Haus.IntegrationTests` (needs Docker). Test each behaviour as low as possible and as high as necessary to prove it cannot regress: logic goes in `tests/Haus.Tests`, and `tests/Haus.IntegrationTests` gets only what depends on Home Assistant's real answers. When several commands share one code path, one integration case covers it.

## Project Structure

```
src/
├── Haus.HassClient/         # IHassClient facade and one <Topic>Client per HA topic,
│                            #   on top of HassApiClient (REST) and HassWebSocketClient (WS);
│                            #   also ITokenProvider and HassJsonOptions
└── Haus/                    # CLI orchestrator
    ├── Auth/                #   OAuth2 PKCE, token storage, browser helper
    │                        #   AuthService implements both IAuthService and ITokenProvider
    ├── Commands/            #   CLI commands, grouped by API domain
    │   ├── State/           #     haus state list|get|set|delete
    │   └── ...
    ├── Output/              #   OutputHelper (table vs JSON rendering)
    ├── CommandTree.cs       #   every command in the tree the command line parses
    └── Program.cs           #   DI, then parse and run
tests/
├── Haus.Tests/              # xUnit tests for both projects
└── Haus.IntegrationTests/   # haus against Home Assistant in a container (Testcontainers)
```

Dependency direction: `Haus → Haus.HassClient`. `Haus.HassClient` takes an `ITokenProvider` instead of `IAuthService`, so it has no dependency on the CLI's OAuth2 flow.

## Architecture Rules

- **Mirror nearby components.** Before adding or modifying a command, read 1-2 similar ones in the same or an adjacent folder. Match their flag names (`--from-file`, `--config-id`, `--object-id`), Settings structure, validation style, error messages, and output shape. New components should look like they belong next to the existing ones — divergences should be intentional, not accidental.
- **Commands** inherit `HausCommand<TSettings>` (`CliCommand<TSettings>` when they need no login) with a nested `Settings` record. Keep handlers thin and delegate to services.
  - Each option and argument is an `Option<T>`/`Argument<T>` field. A static `Define` names the command and binds the settings from the parse result through `Cli.Define`. `CommandTree` adds the command to the tree.
  - Checks across options go in `Settings.Validate()`, which returns the error text or null.
  - Command-line errors exit 255. Failures while running exit 1.
- **Use shared infrastructure.** Commands inject `IHassClient` and call its topic clients (`client.Apps.ListAsync(...)`). A new HA endpoint gets a method on `IHassApiClient` or `IHassWebSocketClient` and a topic client that wraps it. Never create raw `HttpClient` or `ClientWebSocket` in a command.
- **No in-memory filtering via flags.** Don't expose CLI flags/options that imply API-level filtering when the API doesn't support it. Domain-scoped list commands (e.g. `automation list`, `script list` filtering `/api/states` to a single domain) are fine — the command name itself defines the scope, not a user-supplied filter.
- **Each entity-management branch exposes `list`.** Branches that manage configurable entities (`automation`, `script`, `entity`, `state`, ...) should offer a `list` subcommand alongside `get`/`create`/`update`/`delete`. Browsing the inventory is a primary use case and shouldn't require piping `state list` through `grep`.
- **Output**: three modes via `OutputHelper.WriteResult(settings, data, humanOutput, porcelainOutput)`:
  - **Default**: human-friendly output using Spectre.Console. Always invest in making this readable — summarize complex data (e.g. show trigger/action summaries, not raw JSON). Never dump raw JSON as the human output.
  - **`--porcelain`**: plain tab-separated text for grep/cut/awk scripting. Lists use `OutputHelper.WriteColumns` (TSV with header). Key-value uses `OutputHelper.WriteKeyValue` (key\tvalue). Actions output bare identifiers.
  - **`--json`**: structured JSON for machine consumption.
  - Errors to stderr, data to stdout. `HausSettings` implements `IOutputSettings`.
- **Fail fast** with actionable messages (e.g., "Run `haus login` or set HASS_URL/HASS_TOKEN.").
- Commands grouped in subfolders by API domain (`Commands/State/`, `Commands/Service/`, etc.).
- `async Task` everywhere, no `async void`. Pass `CancellationToken` through all async I/O.
- HA entity models as records.
- Entity IDs follow `<domain>.<object_id>` format.

## Coding Conventions

- File-scoped namespaces
- Primary constructors where they improve readability
- `var` when type is obvious
- Nullable reference types enabled
- Methods ~30 lines max
- Async methods suffixed with `Async`
- No `#region` blocks
- Constants over magic strings/numbers
- C# 14 `field` keyword where it reduces boilerplate

## Commits

- Commit messages follow the `commit` skill (Conventional Commits).
- Scopes (omit the scope when a change spans many areas):
  - `auth`: OAuth2 PKCE, token storage, browser helper.
  - `connection`: HassWSApi wrapper, REST client, connection state.
  - `state`: state list/get/set/delete commands.
  - `service`: service list/call commands.
  - `event`: event list/fire commands.
  - `device`: device registry list/get/update/enable/disable commands.
  - `entity`: entity registry list/get/update/enable/disable/hide/show/delete commands.
  - `area`: area registry list/get/create/update/delete commands.
  - `label`: label registry list/get/create/update/delete + assign/remove commands.
  - `automation`: automation get/toggle/create/update/delete commands.
  - `script`: script get/create/update/delete commands.
  - `scene`: scene list/get/create/update/delete/activate commands.
  - `zone`: zone list/get/create/update/delete commands.
  - `integration`: integration list/get/add/configure/reload/enable/disable/delete/reauth/reconfigure commands (config-entry lifecycle + flows).
  - `dashboard`: Lovelace dashboard list/get/create/update/delete + config get/save commands.
  - `update`: update list command (Home Assistant update entities).
  - `log`: error log command.
  - `logbook`: logbook list command.
  - `history`: state history command.
  - `config`: DI registration, hosting setup, config check command.
  - `hass`: hass lifecycle commands (restart/stop/reload).
  - `backup`: backup list/get/create/delete commands (core backup API).
  - `repair`: repair issue list/get/fix/ignore/unignore commands (HA repairs / issue registry).
  - `search`: search related command.
  - `statistics`: statistics list/validate/clear commands (recorder long-term statistics).
  - `marketplace`: marketplace (alias hacs) list/get/install/uninstall + custom list/add/delete commands.
  - `app`: app list/get/configure/start/stop/restart commands (Supervisor apps).
  - `matter`: matter commission command.
  - `zha`: ZHA devices, permit, and Zigbee group management commands.
  - `skill`: skill install command.
- `.githooks/pre-commit` formats the staged C#, project and XAML files with CSharpier and only checks those with unstaged changes. CI fails on unformatted files. Enable the hook once per clone with `git config core.hooksPath .githooks`.

## Releases

- Releases follow the `release` skill.
  The workflows take the version from the tag, so a release needs no commit.

## Skills

- When adding or modifying CLI commands, update `.claude/skills/haus/SKILL.md` to reflect the changes.
- When adding a new command scope, add it to the scopes under Commits above.
- When adding user-facing features, update `README.md` to reflect the changes.

## Configuration

OAuth2 browser login (`haus login`), or env vars: `HASS_URL`, `HASS_TOKEN`.
