---
name: haus
description: Run Haus CLI commands to interact with Home Assistant (states, services, events, entities)
user-invocable: true
---

# Haus CLI Skill

Use the Haus CLI to interact with the user's Home Assistant instance. Run commands via `dotnet run --project src/Haus --`.

## Output Flags

All commands support these global output flags:
- `--json` — structured JSON for machine consumption
- `--porcelain` — plain tab-separated text for grep/cut/awk scripting
- `--wide` — show long table cells in full instead of cutting them with `…`

**Claude should always pass `--json` or `--porcelain`.** The default output is Spectre.Console tables (rounded borders, colors, multi-line cells) designed for humans at a terminal, with ANSI markup that's noisy for an LLM to parse.

Tables fit the terminal width, or `COLUMNS` when it is set, and cut long cells with `…`.
If that would cut a column below 12 characters, each row is shown as a block instead: the first cell on its own line, then one indented line per remaining column.
Output that goes to a pipe or a file without `COLUMNS` is 80 columns wide, and has no limit with `--wide`.

- Use `--json` when extracting specific fields or working with nested data (attributes, registry metadata, traces).
- Use `--porcelain` when filtering with grep/cut/awk (`helper list --porcelain | grep input_boolean`) or when a flat tabular view is enough.
- Errors go to stderr — append `2>/dev/null` when piping, or `2>&1 | tail` to capture both streams.

## Commands

### skill install — Install this skill for Claude Code, agy or pi
```bash
dotnet run --project src/Haus -- skill install [--agent claude|agy|pi] [-f|--force]
```
Writes the embedded skill file to the agent's skill folder: `~/.claude/skills/haus/` for Claude Code, `~/.gemini/config/skills/haus/` for agy, `~/.pi/agent/skills/haus/` for pi. Without `--agent` it installs for the agent haus runs in, or for Claude Code from a plain shell. The embedded version is generated at build time so the examples use the published `haus` binary rather than the dev-time invocation. `--force` overwrites an existing file.
When haus runs inside one of these agents and the agent's copy of the skill is missing or differs from the embedded one, haus prints one tip on stderr naming the command to run. It prints the tip once per agent session, or once a day when no session ID is set.

### login — Authenticate with Home Assistant
```bash
dotnet run --project src/Haus -- login [url] [--no-browser]
```
- `[url]` — HA URL (default: `HASS_URL` env var or `http://homeassistant.local:8123`)
- Opens a browser for OAuth2 login and waits for the redirect to `http://localhost:18123/`
- `--no-browser` — prints the login URL instead and accepts the redirect URL (`http://localhost:18123/?code=…&state=…`) pasted on stdin. Whichever arrives first, paste or redirect, completes login. Use it over SSH or when the browser runs on another device.
- Switches to `--no-browser` by itself when `SSH_CONNECTION` is set, when Linux has neither `DISPLAY` nor `WAYLAND_DISPLAY`, or when opening the browser fails
- The login needs a person at the browser, so an agent can't complete it alone: hand the printed URL to the user

### status — Check API connectivity
```bash
dotnet run --project src/Haus -- status
```
Shows the Home Assistant version from `/api/config` and the API message from `/api/`. If `/api/config` fails, the version stays empty, a warning goes to stderr, and the message still shows.

### state list — List all entity states
```bash
dotnet run --project src/Haus -- state list
```
To find entities in a specific domain (e.g. automations, lights), use `--porcelain` and pipe through grep:
```bash
dotnet run --project src/Haus -- state list --porcelain 2>/dev/null | grep automation
```

### state get — Get state and attributes of an entity
```bash
dotnet run --project src/Haus -- state get <entity_id>
```
Example: `state get automation.morning_routine`, `state get light.kitchen`

### state set — Set state of an entity
```bash
dotnet run --project src/Haus -- state set <entity_id> <state> [--attributes '<JSON>']
```
Example: `state set sensor.custom "42" --attributes '{"unit_of_measurement":"°C"}'`

### state delete — Remove an entity from the state machine
```bash
dotnet run --project src/Haus -- state delete <entity_id>
```

### event list — List event types
```bash
dotnet run --project src/Haus -- event list
```

### event fire — Fire a custom event
```bash
dotnet run --project src/Haus -- event fire <event_type> [--data '<JSON>' | --from-file <PATH>]
```
Example: `event fire my_event --data '{"key":"value"}'`. Use `--from-file=-` to read JSON from stdin.

### device list — List all devices
```bash
dotnet run --project src/Haus -- device list
```
Lists the device registry (physical/logical devices, distinct from their entities), sorted by name. Columns: device ID, name, manufacturer, model, area, status (active/disabled).

### device get — Show device registry details
```bash
dotnet run --project src/Haus -- device get <device_id>
```
Shows manufacturer/model, versions, area, config entries, labels, and the user-set vs. integration-supplied name.

### device update — Update a device
```bash
dotnet run --project src/Haus -- device update <device_id> [--name <NAME>] [--area <AREA_ID>]
```
At least one field is required.
`--name` sets the user-facing name (pass empty to revert to the integration's name).
Pass an empty `--area` to clear the area.
Device deletion is not exposed because HA removes a device only when you detach it from its config entries.

### device enable / disable — Enable or disable a device
```bash
dotnet run --project src/Haus -- device enable <device_id>
dotnet run --project src/Haus -- device disable <device_id>
```
Disabling a device also disables its entities.

### entity list — List all registered entities
```bash
dotnet run --project src/Haus -- entity list
```
Returns every entity in the entity registry, including disabled and hidden ones (unlike `state list`, which only returns entities with current state). Each row shows entity ID, display name, integration platform, area, and status (active/disabled/hidden).

### entity get — Show registry metadata for an entity
```bash
dotnet run --project src/Haus -- entity get <entity_id>
```
Returns registry metadata: platform, area, device, icon, category, disabled/hidden status. For runtime state, use `state get` instead.

### search related — Find what references an item
```bash
dotnet run --project src/Haus -- search related <item_id> [-t|--type <TYPE>]
```
Lists the automations, scripts, scenes, groups, devices, areas, integrations and other items related to an item.
Without `--type`, haus works out the type from the ID: `domain.object_id` is an entity, a 26-character ULID is a config entry, and 32 hex characters are a device.
An entity ID of an automation, group, person, scene or script is searched as that type, which finds what it references (entities, devices, areas, labels, its blueprint) and what it belongs to.
`-t entity` finds what references it instead, such as a script that calls the automation.
Any other ID needs `--type`, for example an area or a label. Types: `area`, `automation`, `automation_blueprint`, `config_entry`, `device`, `entity`, `floor`, `group`, `integration`, `label`, `person`, `scene`, `script`, `script_blueprint`.
Home Assistant only finds references it tracks, such as targets and `entity_id` fields. An entity ID passed as script data, or a script called through `action: script.<name>`, does not show up.

### entity update — Update an entity's registry fields
```bash
dotnet run --project src/Haus -- entity update <entity_id> [--name <NAME>] [--icon <ICON>] [--area <AREA_ID>] [--new-id <ENTITY_ID>]
```
At least one field is required. An empty `--name` reverts to the integration's name, and an empty `--icon` or `--area` clears it. All changes go to Home Assistant in one update, so `--new-id` combines with the other options.

Use `--new-id` to rename the entity ID itself (e.g. `sensor.temp_123` → `sensor.living_room_temp`).
The new ID must share the same domain prefix.
Only the registry entry is renamed.
HA does not rewrite references.
Automations, scripts, groups, template entities, and dashboards that use the old ID keep pointing at it.
Before renaming an ID, run `search related <old_entity_id> -t entity` to see what uses it, then update those items afterwards.
The command prints a reminder to stderr.

### entity enable / disable / hide / show — Change entity status
```bash
dotnet run --project src/Haus -- entity enable <entity_id>
dotnet run --project src/Haus -- entity disable <entity_id>
dotnet run --project src/Haus -- entity hide <entity_id>
dotnet run --project src/Haus -- entity show <entity_id>
```
Enables, disables, hides from the UI, or unhides an entity in the registry.

### entity delete — Remove an entity from the registry
```bash
dotnet run --project src/Haus -- entity delete <entity_id>
```
Destructive. Removes the entity from the registry; some integrations will recreate it on next discovery.

### area list — List all areas
```bash
dotnet run --project src/Haus -- area list
```
Lists every area in the area registry, sorted by name. Each row shows area ID, name, floor, icon, and labels.

### area get — Show area registry details
```bash
dotnet run --project src/Haus -- area get <area_id>
```
Shows the area's name, floor, icon, picture, aliases, and labels. Exits non-zero if the area does not exist.

### area create — Create a new area
```bash
dotnet run --project src/Haus -- area create --name <NAME> [--icon <ICON>] [--floor <FLOOR_ID>]
```
HA assigns the `area_id` from the name (returned on create). Example: `area create --name "Living Room" --icon mdi:sofa`.

### area update — Update an area
```bash
dotnet run --project src/Haus -- area update <area_id> [--name <NAME>] [--icon <ICON>] [--floor <FLOOR_ID>]
```
At least one field is required. Pass an empty string to `--icon`/`--floor` to clear it.

### area delete — Delete an area
```bash
dotnet run --project src/Haus -- area delete <area_id>
```
Removes the area from the registry. Entities and devices assigned to it become unassigned.

### label list — List all labels
```bash
dotnet run --project src/Haus -- label list
```
Lists every label (HA 2024.4+), sorted by name. Columns: label ID, name, color, icon, description.

### label get — Show label registry details
```bash
dotnet run --project src/Haus -- label get <label_id>
```

### label create — Create a new label
```bash
dotnet run --project src/Haus -- label create --name <NAME> [--color <COLOR>] [--icon <ICON>] [--description <TEXT>]
```
HA assigns the `label_id` from the name (returned on create). Example: `label create --name "Critical" --color red --icon mdi:alert`.

### label update — Update a label
```bash
dotnet run --project src/Haus -- label update <label_id> [--name <NAME>] [--color <COLOR>] [--icon <ICON>] [--description <TEXT>]
```
At least one field is required. Pass an empty string to `--color`/`--icon`/`--description` to clear it.

### label delete — Delete a label
```bash
dotnet run --project src/Haus -- label delete <label_id>
```

### label assign — Attach a label to entities, areas, or devices
```bash
dotnet run --project src/Haus -- label assign <label_id> [--entity <ENTITY_ID>]... [--area <AREA_ID>]... [--device <DEVICE_ID>]...
```
`--entity`, `--area`, and `--device` are repeatable, so one call can label many targets at once.
Targets that already carry the label are left unchanged.
The command fails if the label does not exist (create it first) or if a named entity, area, or device is not in the registry.

### label remove — Detach a label from entities, areas, or devices
```bash
dotnet run --project src/Haus -- label remove <label_id> [--entity <ENTITY_ID>]... [--area <AREA_ID>]... [--device <DEVICE_ID>]...
```
Mirror of `assign`.
Works even for a deleted label ID (useful for cleaning up stale references).

### helper list — List all UI helpers
```bash
dotnet run --project src/Haus -- helper list
```
Shows every helper across `input_boolean`, `input_text`, `input_number`, `input_select`, `input_datetime`, `counter`, and `timer` with entity_id, kind, name, and current state.

### helper get — Show a helper's stored configuration
```bash
dotnet run --project src/Haus -- helper get <entity_id>
```
Shows the stored configuration fields for a UI-managed helper (such as `min`, `max`, `step`, `options`, `duration`, `initial`, and `restore`).

### helper create boolean — Create an input_boolean
```bash
dotnet run --project src/Haus -- helper create boolean --name <NAME> [--object-id <ID>] [--icon <ICON>] [--initial true|false]
```
Example: `helper create boolean --name "Bedtime lock" --object-id bedtime_lock`.
If `--object-id` is set, entity_id is aligned to `input_boolean.<object-id>`.
Otherwise HA derives it from `--name`.

### helper create text — Create an input_text
```bash
dotnet run --project src/Haus -- helper create text --name <NAME> [--object-id <ID>] [--icon <ICON>] [--initial <V>] [--min <N>] [--max <N>] [--mode text|password] [--pattern <REGEX>]
```

### helper create number — Create an input_number
```bash
dotnet run --project src/Haus -- helper create number --name <NAME> --min <N> --max <N> [--object-id <ID>] [--icon <ICON>] [--step <N>] [--initial <N>] [--mode box|slider] [--unit <UNIT>]
```
`--min` and `--max` are required.

### helper create select — Create an input_select
```bash
dotnet run --project src/Haus -- helper create select --name <NAME> --options <CSV> [--object-id <ID>] [--icon <ICON>] [--initial <V>]
```
Example: `helper create select --name "Mode" --options "auto,manual,off" --initial auto`.

### helper create datetime — Create an input_datetime
```bash
dotnet run --project src/Haus -- helper create datetime --name <NAME> [--has-date] [--has-time] [--object-id <ID>] [--icon <ICON>] [--initial <ISO>]
```
At least one of `--has-date` or `--has-time` is required.

### helper create counter — Create a counter
```bash
dotnet run --project src/Haus -- helper create counter --name <NAME> [--object-id <ID>] [--icon <ICON>] [--initial <N>] [--min <N>] [--max <N>] [--step <N>] [--restore]
```

### helper create timer — Create a timer
```bash
dotnet run --project src/Haus -- helper create timer --name <NAME> --duration <DUR> [--object-id <ID>] [--icon <ICON>] [--restore]
```
`--duration` accepts shorthand like `30s`, `5m`, `1h`.

### helper update — Update a helper's stored configuration
```bash
dotnet run --project src/Haus -- helper update <entity_id> --data '<JSON>' | --from-file <PATH>
```
Updates stored configuration fields on a UI-managed helper, such as `{"max": 200}` on an `input_number` or `{"options": ["a", "b"]}` on an `input_select`.

### helper delete — Delete a helper
```bash
dotnet run --project src/Haus -- helper delete <entity_id>
```
Removes the helper's config and registry entry (unlike `entity delete`, which only removes the registry entry).
Takes `input_boolean`, `input_text`, `input_number`, `input_select`, `input_datetime`, `counter` and `timer` entities. Any other domain is a usage error (exit 255).

### service list — List available services by domain
```bash
dotnet run --project src/Haus -- service list
```

### automation list — List all automations
```bash
dotnet run --project src/Haus -- automation list
```
Shows every `automation.*` entity with alias, on/off state, and last-changed timestamp. Use `--porcelain` for grep-friendly output.

### automation get — Get automation configuration
```bash
dotnet run --project src/Haus -- automation get <automation_id>
```
Example: `automation get automation.morning_routine`
Shows alias, state, mode, triggers, conditions, and actions summary. Use `--json` for the full config.

### automation trace — View recent execution traces
```bash
dotnet run --project src/Haus -- automation trace <automation_id> [--last | --run <run_id>]
```
Without flags: table of the last 10 runs (run ID, started, trigger, result, duration). With `--last`: expanded step tree of the most recent run (timestamps, container types, service calls, condition results, delays). With `--run <id>`: same expansion for a specific run. Closes the "why didn't my automation fire?" debugging loop — shows skipped conditions, not just successful fires. An automation that hasn't fired (yet) returns a clear empty-state message.

### automation toggle — Toggle an automation on/off
```bash
dotnet run --project src/Haus -- automation toggle <automation_id>
```
Example: `automation toggle automation.morning_routine`. Order-dependent — use `enable`/`disable` for idempotent scripted control.

### automation enable — Enable an automation (idempotent)
```bash
dotnet run --project src/Haus -- automation enable <automation_id>
```
Wraps `automation.turn_on`. Safe to re-run.

### automation disable — Disable an automation (idempotent)
```bash
dotnet run --project src/Haus -- automation disable <automation_id>
```
Wraps `automation.turn_off`. Safe to re-run.

### automation create — Create a new automation
```bash
dotnet run --project src/Haus -- automation create (--data '<JSON>' | --from-file <PATH>) [--config-id <ID>]
```
Provide the configuration via `--data` (inline JSON) or `--from-file` (path; use `--from-file=-` for stdin) — exactly one is required. `--config-id` sets the storage config ID; omit it to auto-generate a millisecond-timestamp ID (same convention as the HA UI). When `--config-id` is provided, the entity_id is aligned to `automation.<config-id>` (HA's alias-derived default is overridden). Without it, the entity_id stays alias-derived. Fails if the chosen config ID is already in use. The output names the entity_id. Home Assistant saves the config to `automations.yaml` and loads it afterwards, so the command waits up to five seconds for the entity. If none appears, it exits 1: the automation is saved, but `configuration.yaml` probably lacks `automation: !include automations.yaml`.

### automation update — Update an automation's configuration
```bash
dotnet run --project src/Haus -- automation update <automation_id> (--data '<JSON>' | --from-file <PATH>)
```
Use `automation get --json` to get the current config, modify it, then pass back via `--data` or `--from-file` (use `--from-file=-` for stdin — avoids shell-quoting pain when configs contain Jinja).

### automation delete — Delete an automation
```bash
dotnet run --project src/Haus -- automation delete <automation_id>
```
Example: `automation delete automation.old_routine`

### script list — List all scripts
```bash
dotnet run --project src/Haus -- script list
```
Shows every `script.*` entity with alias and last-triggered timestamp. Use `--porcelain` for grep-friendly output.

### script get — Get script configuration
```bash
dotnet run --project src/Haus -- script get <script_id>
```
Example: `script get script.notify_all_phones`
Shows alias, mode, fields, and a sequence summary. Use `--json` for the full config.

### script create — Create a new script
```bash
dotnet run --project src/Haus -- script create --object-id <ID> (--data '<JSON>' | --from-file <PATH>)
```
`--object-id` is the part after `script.` and becomes the entity name (e.g. `notify_all_phones` → `script.notify_all_phones`). Provide the configuration via `--data` (inline JSON) or `--from-file` (path; use `--from-file=-` for stdin). Useful for wrapping multi-target service calls (e.g. `notify.send_message` to several phones) into a single reusable script. Fails if a script already uses the object ID. `script update` replaces an existing one. Like `automation create`, it waits up to five seconds for Home Assistant to load the script, and exits 1 if it doesn't (the script is saved in `scripts.yaml`).

### script update — Update a script's configuration
```bash
dotnet run --project src/Haus -- script update <script_id> (--data '<JSON>' | --from-file <PATH>)
```
Use `script get --json` to get the current config, modify it, then pass back via `--data` or `--from-file`.

### script delete — Delete a script
```bash
dotnet run --project src/Haus -- script delete <script_id>
```
Example: `script delete script.old_routine`

### scene list — List all scenes
```bash
dotnet run --project src/Haus -- scene list
```
Shows every `scene.*` entity with name, type (config/runtime), entity count, and last-activated timestamp. **Config scenes** are persisted and editable via this CLI. **Runtime scenes** are created by automations using the `scene.create` service (e.g. for snapshot/restore) — they appear here for visibility but aren't editable or deletable; they disappear on HA restart.

### scene get — Get scene details
```bash
dotnet run --project src/Haus -- scene get <scene_id>
```
For config scenes: shows name, icon, entities and their target states. For runtime scenes: shows the entity list captured in the snapshot. Use `--json` for the full config body (config scenes only).

### scene create — Create a new scene
```bash
dotnet run --project src/Haus -- scene create (--data '<JSON>' | --from-file <PATH>) [--config-id <ID>]
```
JSON requires `name` and `entities` (a dict mapping entity_id → state string or `{state, ...attrs}` object). `--config-id` sets the storage config ID; omit to auto-generate. Fails if the chosen config ID is already in use. The output names the entity_id. Like `automation create`, it waits up to five seconds for Home Assistant to load the scene, and exits 1 if it doesn't (the scene is saved in `scenes.yaml`).

### scene update — Update a config scene
```bash
dotnet run --project src/Haus -- scene update <scene_id> (--data '<JSON>' | --from-file <PATH>)
```
Refuses runtime scenes with a clear error.

### scene delete — Delete a config scene
```bash
dotnet run --project src/Haus -- scene delete <scene_id>
```
Refuses runtime scenes with a clear error.

### scene activate — Activate a scene (apply target states)
```bash
dotnet run --project src/Haus -- scene activate <scene_id> [--transition <SECONDS>]
```
Wraps `scene.turn_on`. `--transition` applies to compatible entities (e.g. lights fade over N seconds).

### dashboard list — List Lovelace dashboards
```bash
dotnet run --project src/Haus -- dashboard list
```
Shows every dashboard from the Lovelace registry (`lovelace/dashboards/list`), including the default dashboard (`lovelace`). Columns: url_path, title, icon, mode (storage/yaml/auto-gen), sidebar visibility, admin-only.

HA only gives the default dashboard a registry entry on the first start after its config was saved. Until then haus lists it as "Overview" with mode `auto-gen` or, once saved, `storage`. In `auto-gen` mode, HA generates the dashboard from the entities.

### dashboard get — Show dashboard registry props and view summary
```bash
dotnet run --project src/Haus -- dashboard get <url_path>
```
Combines `lovelace/dashboards/list` (registry props) with `lovelace/config` (view summary). `--json` returns `{registry, config}`.

Use `lovelace` for the default dashboard. For a dashboard with no saved config yet, the view summary is replaced by a hint and `config` is left out. The default dashboard without a registry entry has an empty `id`.

### dashboard create — Create a new dashboard
```bash
dotnet run --project src/Haus -- dashboard create --url-path <PATH> --title <TITLE> [--icon <ICON>] [--sidebar show|hide] [--access admin|everyone]
```
Creates a storage-mode dashboard via `lovelace/dashboards/create`. The new dashboard has an empty config. Use `dashboard config save` to populate it. `--url-path` must be unique. HA requires it to contain a `-`. By default the dashboard shows in the sidebar and is open to everyone.

### dashboard update — Update a dashboard's registry props
```bash
dotnet run --project src/Haus -- dashboard update <url_path> [--title <T>] [--icon <I>] [--sidebar show|hide] [--access admin|everyone]
```
Updates registry-level fields (title, icon, sidebar, access) via `lovelace/dashboards/update`. Pass an empty `--icon ""` to clear. At least one field is required. YAML-mode dashboards are rejected with a clear error.

### dashboard delete — Delete a dashboard
```bash
dotnet run --project src/Haus -- dashboard delete <url_path>
```
Removes the dashboard registry entry via `lovelace/dashboards/delete`. HA may refuse to delete the default dashboard.

`update` and `delete` exit 1 on the default dashboard while it has no registry entry, and say to save its config and restart Home Assistant.

### dashboard config get — Get a dashboard's view config
```bash
dotnet run --project src/Haus -- dashboard config get <url_path>
```
Returns the views/cards config via `lovelace/config`. Default: human-readable summary table of views (title, path, icon, card count). Use `--json` for the full config body, for example to pipe into a script that edits it before calling `dashboard config save`. If a dashboard has no saved config yet, HA generates it from the entities, so the command exits 1 and tells you to save one.

### dashboard config save — Replace a dashboard's view config
```bash
dotnet run --project src/Haus -- dashboard config save <url_path> (--data '<JSON>' | --from-file <PATH>)
```
Replaces the views/cards wholesale via `lovelace/config/save`. The JSON must be an object with a `views` array. Use `--from-file=-` to pipe from stdin. Only storage-mode dashboards are editable; YAML-mode is rejected.

### update list — List update entities and their availability
```bash
dotnet run --project src/Haus -- update list
```
Shows all `update.*` entities with installed version, latest version, and status (available/available (read-only)/installing/skipped/up to date). Updates with state `on` are sorted first. `available (read-only)` means HA detected a new version but the integration doesn't expose an install action — upgrade has to happen on the device itself (e.g. `pihole -up`).

### zone list — List geofence zones
```bash
dotnet run --project src/Haus -- zone list
```
Shows every `zone.*` entity with name, coordinates, radius, person count inside, and whether it's editable via this CLI. Includes `zone.home`, UI-configured zones, and YAML-configured zones.

### zone get — Show full zone details
```bash
dotnet run --project src/Haus -- zone get <zone_id>
```
Example: `zone get zone.home`. Shows coordinates, radius, passive/active, icon, and currently-inside persons.

### zone create — Create a geofence zone
```bash
dotnet run --project src/Haus -- zone create --name <NAME> --lat <LAT> --lng <LNG> [--radius <METERS>] [--icon <ICON>] [--passive]
```
Creates a UI-managed zone and returns its `entity_id` (for example `zone.work`).

### zone update — Update a zone
```bash
dotnet run --project src/Haus -- zone update <zone_id> [--radius <METERS>] [--lat <LAT>] [--lng <LNG>] [--icon <ICON>] [--passive | --active] [--data '<JSON>' | --from-file <PATH>]
```
Partial flags merge with the current zone state; `--data`/`--from-file` replace the body wholesale (and cannot be combined with partial flags).

**zone.home** is special: it's linked to HA's installation coordinates (`config/core/update`), not the zone storage. Only `--radius`, `--lat`, `--lng` are supported on zone.home; `--icon`, `--passive`, `--data`, `--from-file` are rejected with a clear error.

YAML-configured zones are not editable via this command (HA's storage backend doesn't expose them).

### zone delete — Delete a geofence zone
```bash
dotnet run --project src/Haus -- zone delete <zone_id>
```
Deletes a UI-managed zone.
`zone.home` cannot be deleted.

### integration list — List integration config entries
```bash
dotnet run --project src/Haus -- integration list
```
Shows every config entry (an instance of an integration, e.g. one Dreame vacuum, one MQTT broker). Columns: entry_id, domain, title, state (`loaded`/`not_loaded`/`setup_error`/`setup_retry`), and whether the entry exposes an options flow.

### integration get — Show config entry details and options schema
```bash
dotnet run --project src/Haus -- integration get <entry_id>
```
Shows entry metadata (domain, title, state, source, supports_options) and, if the entry supports an options flow, the first step's fields (name, type, default, required) or menu options.
The defaults are the entry's current options.
A section shows as its own row with its fields indented below it. In `--data`, pass those fields inside the section object: `{"advanced": {"debug": true}}`.
`--porcelain` names them `section.field`.
Current values of secret fields (password fields, and names like `access_code`, `token` or `api_key`) show as `••••••`, also in `--json`.
The flow is closed again afterwards, so nothing changes.
Later steps of a multi-step flow only appear after the step before them is submitted. Run `integration configure --start`, or run `integration configure` in a terminal, to step through them.

### integration add — Start a config flow to add an integration or helper
```bash
dotnet run --project src/Haus -- integration add <domain>
dotnet run --project src/Haus -- integration add <domain> (--data '<JSON>' | --from-file <PATH>)
dotnet run --project src/Haus -- integration add <domain> --step-data 'user={"next_step_id": "sensor"}' --step-data 'sensor={"name": "Battery", "state": "{{ 1 }}"}'
dotnet run --project src/Haus -- integration add <domain> --start
dotnet run --project src/Haus -- integration add <domain> --flow <FLOW_ID> [--data '<JSON>' | --from-file <PATH>]
```
Starts a new config flow for an integration or config-entry helper (such as a UI `template` sensor).

Without `--data`, `--from-file`, `--step-data`, `--start` or `--flow`, haus starts the flow, prints the first step's menu or schema, and aborts the flow so nothing stays open in Home Assistant.

With `--data`, `--from-file` or repeatable `--step-data STEP=JSON`, haus walks the flow to the end and creates the config entry.
`--start` and `--flow <FLOW_ID>` step through the flow one call at a time, leaving the flow open between calls, just like `integration configure`.

On success, `--json` returns `entry_id`, `domain`, `title`, `entity_ids`, and the raw `result` object.
`entity_ids` lists the entities Home Assistant registered for the new entry.
`--porcelain` prints the created `entry_id`.

### integration configure — Submit options for a config entry
```bash
dotnet run --project src/Haus -- integration configure <entry_id> (--data '<JSON>' | --from-file <PATH>)
dotnet run --project src/Haus -- integration configure <entry_id> --step-data 'Lan={"cache_size": 5}'
dotnet run --project src/Haus -- integration configure <entry_id>
dotnet run --project src/Haus -- integration configure <entry_id> --start
dotnet run --project src/Haus -- integration configure <entry_id> --flow <FLOW_ID> [--data '<JSON>' | --from-file <PATH>]
```
You can go through the options flow all at once, interactively in a terminal, or one step per call.

**All at once** with `--data`, `--from-file` or `--step-data`: haus runs the flow to the end and saves the options.
`--data` (or `--from-file`, `--from-file=-` for stdin) gives input for the first step, and repeatable `--step-data STEP=JSON` gives input for a step by its step ID.
A step the flow visits more than once, such as a menu it returns to, takes one `--step-data` per visit, in the order given.
If the flow reaches a step again after its input has run out, haus stops, names the step, and saves nothing.
Every field you leave out keeps its current value, inside sections too, so pass only the fields that change.
A step without input is submitted with its current values.
A menu step takes `{"next_step_id": "<option>"}`, and without it the error lists the options.
A name that is not a field of its step is an error that lists the step's fields.
If Home Assistant rejects a step, the error names the step and its errors, and nothing is saved.
Input the flow did not use comes with a warning that counts it per step.

**Asked field by field** when run in a terminal without input: haus asks for each field of each step, with the current value as the answer an empty line gives.
Booleans are yes/no, select fields offer their choices, number fields only take numbers, and secret fields are hidden (an empty answer keeps the current one).
Fields whose current value is a list or an object take JSON.
A rejected step shows its errors and is asked again.
Without a terminal, or with `--json`/`--porcelain`, it fails with a message instead of asking.

**One step per call** for scripts and agents that need to see each step before they fill it:
`--start` starts the flow and shows its first step and `flow_id`, without submitting anything.
`--flow <FLOW_ID> --data '<JSON>'` submits the step the flow is at (fields left out keep their current values) and shows the next step, until the last step saves the options.
`--flow <FLOW_ID>` without `--data` shows the step the flow is at.
A rejected step shows its errors, and the flow stays at that step.
`--porcelain` prints `flow_id`, `step_id` and `type`, a blank line, then the fields as with `integration get`. `--json` prints the step.
A flow stays open in Home Assistant until it ends or Home Assistant restarts.

Home Assistant does not return the saved options, so success only names the entry (and the steps, when there were several).

### integration reload — Reload a config entry
```bash
dotnet run --project src/Haus -- integration reload <entry_id>
```
The UI's reload button. Applies to entries in `loaded`/`setup_error`/`setup_retry` state. If the integration can't hot-unload, HA reports that a restart is required (the command tells you). Errors with `Entry cannot be reloaded` when the entry isn't in a reloadable state.
A disabled entry is an error that points to `integration enable`, which loads it.
If the entry isn't `loaded` after the reload, for example `setup_retry` because a device is offline, the command fails and names the state and HA's reason.

### integration enable — Enable a disabled config entry
```bash
dotnet run --project src/Haus -- integration enable <entry_id>
```

### integration disable — Disable a config entry without removing it
```bash
dotnet run --project src/Haus -- integration disable <entry_id>
```
Unloads the entry and its entities without deleting its configuration; re-enable to restore. May report that a restart is required.

### integration delete — Delete a config entry
```bash
dotnet run --project src/Haus -- integration delete <entry_id>
```
Destructive.
Deletes the config entry (equivalent to deleting the integration instance in the UI).
Devices and entities it created are removed.

### integration reauth — Complete a pending reauthentication
```bash
dotnet run --project src/Haus -- integration reauth <entry_id> [--data '<JSON>' | --from-file <PATH>]
```
Fixes credential failures (e.g. a 401 after a password change). Reauth flows are **started by HA automatically** when an integration's credentials fail — this command finds that pending flow and completes it; it cannot start one. Run without `--data` to see which fields the flow wants (usually username/password), then submit them with `--data`. Errors with `No reauth flow is pending` when nothing needs re-authentication. OAuth integrations use a browser step that can't be finished from the CLI (the command prints the URL to open).

### integration reconfigure — Change connection settings
```bash
dotnet run --project src/Haus -- integration reconfigure <entry_id> [--data '<JSON>' | --from-file <PATH>]
```
The user-startable sibling of reauth — proactively change an entry's host, credentials, or other connection settings (for integrations that support it). Run without `--data` to inspect the fields; submit with `--data`. Fails with `Reconfigure not available` if the integration has no reconfigure step.
Without `--data`, `--porcelain` prints `step_id` and `type`, a blank line, then the fields as with `integration get`. `integration reauth` and `repair fix` print a step the same way.
Some steps wait for something outside Home Assistant, such as a GitHub device login. haus then prints what to do, for example `Waiting for wait_for_device: url https://github.com/login/device, code C26A-C8C5`, and waits until the step is done. The line goes to stderr with `--json` or `--porcelain`. After 15 minutes, or on Ctrl-C, haus aborts the flow and nothing is saved. `integration configure`, `integration reauth` and `repair fix` wait the same way.

### integration diagnostics — Dump redacted diagnostics JSON
```bash
dotnet run --project src/Haus -- integration diagnostics <entry_id>
```
Downloads the integration's redacted diagnostics document (the UI's "Download diagnostics"). Default output summarizes the top-level keys; use `--json` for the full document (ideal for attaching to a bug report or handing to an AI for analysis). Exits non-zero if the integration doesn't provide diagnostics.

### repair list — List repair issues
```bash
dotnet run --project src/Haus -- repair list
```
Everything under Settings → Repairs: problems integrations have raised for a human to act on (deprecated YAML, a failed re-auth, a unit that changed). Columns: domain, issue title, severity (`critical`/`error`/`warning`), whether it has a fix flow, whether it's ignored, and the HA version it breaks in. Ignored issues sort last, most severe first.

Issues carry no text of their own — only a translation key — so titles and descriptions are resolved from HA's translations and appear in all three output modes. If an integration ships no translation, the title falls back to `domain: key`.

### repair get — Show an issue's details
```bash
dotnet run --project src/Haus -- repair get <domain> <issue_id>
```
Full detail for one issue: resolved title and description, severity, when it was raised, the `learn_more_url`, the version it breaks in, and the integration's own issue data payload. Use `--json` for the complete document. Errors if no such issue is currently raised.

### repair fix — Run an issue's fix flow
```bash
dotnet run --project src/Haus -- repair fix <domain> <issue_id> [--data '<JSON>' | --from-file <PATH>]
```
Runs the repair's fix flow (the UI's "Fix" button). Most repairs are a single confirmation with no fields. Those complete in one invocation without `--data`. A flow that takes input prints the step's description and its fields (or, for a menu step, each option with its label) and exits without changing anything. Re-run with `--data` to submit. Inspecting always aborts the flow server-side, so looking is free.

Errors with an actionable message when the issue has no fix flow (`is_fixable: false`) — those have to be resolved at the source, or dismissed with `repair ignore`.

Some flows end in an abort rather than completing, often because you picked an option like "keep it" from a menu. Haus prints `Flow ended for <domain>/<issue_id>: <reason>` followed by the integration's explanation (for example where to fix it by hand), applies no fix, and exits with 0. Check `repair list` to see whether the issue is still open.

A step that continues in the browser prints its description and the URL to open, and exits with 0.

**This is the one destructive command in the branch.** A fix flow does real work: deleting an orphaned area, removing an unused blueprint, migrating a config entry. Read `repair get` first.

### repair ignore — Dismiss an issue
```bash
dotnet run --project src/Haus -- repair ignore <domain> <issue_id>
```
Hides the issue from the repairs list. It stays hidden until an integration raises it again. Reversible with `repair unignore`.

### repair unignore — Surface a dismissed issue again
```bash
dotnet run --project src/Haus -- repair unignore <domain> <issue_id>
```

### app list — List installed apps
Needs the Supervisor (Home Assistant OS or Supervised).
```bash
dotnet run --project src/Haus -- app list
```

### app get — Show an app's details and current options
```bash
dotnet run --project src/Haus -- app get <slug>
```

### app configure — Change an app's options
Only the options in `--data` change. The others keep their current value.
Restart the app afterwards so it picks them up.
```bash
dotnet run --project src/Haus -- app configure <slug> --data '{"log_level": "debug"}'
```

### app start / stop / restart — Control an app
```bash
dotnet run --project src/Haus -- app restart <slug>
```

Update an app with `update install` on its update entity.

### matter commission — Pair a new Matter device
Takes the `MT:` QR payload or the 11- or 21-digit pairing code.
Onboards over Bluetooth by default. Pass `--network-only` to search only the IP network for devices already shared from another controller.
```bash
dotnet run --project src/Haus -- matter commission <code> [--network-only]
```

### zha: Manage ZHA devices and native Zigbee groups
```bash
dotnet run --project src/Haus -- zha device list
dotnet run --project src/Haus -- zha device get <ieee>
dotnet run --project src/Haus -- zha permit [--duration <DURATION>] [--ieee <IEEE>]
dotnet run --project src/Haus -- zha group list
dotnet run --project src/Haus -- zha group get <group_id>
dotnet run --project src/Haus -- zha group create --name <NAME> [--member <IEEE[/ENDPOINT]>] [--group-id <GROUP_ID>]
dotnet run --project src/Haus -- zha group delete <group_id>
dotnet run --project src/Haus -- zha group member add <group_id> --member <IEEE[/ENDPOINT]>
dotnet run --project src/Haus -- zha group member remove <group_id> --member <IEEE[/ENDPOINT]>
```
`--member` accepts repeatable or comma-separated `<ieee>[/<endpoint_id>]` entries (endpoint defaults to `1`).
`--duration` accepts durations like `60s` or `2m`, from 0s to 254s. Passing `0s` closes joining.

### update install — Install an available update
```bash
dotnet run --project src/Haus -- update install <entity_id> [--version <VERSION>] [--backup]
```
Example: `update install update.home_assistant_core_update --backup`
Defaults to the latest version. `--backup` creates a backup first (only supported by some integrations).

### service call — Call a service
```bash
dotnet run --project src/Haus -- service call <domain.service> [--entity <entity_id>] [--data '<JSON>' | --from-file <PATH>]
```
Examples:
- `service call light.turn_on --entity light.kitchen`
- `service call light.turn_on --data '{"entity_id":"light.bedroom","brightness":200}'`
- `service call notify.mobile_app --from-file payload.json`

### template render — Render a Jinja2 template against current HA state
```bash
dotnet run --project src/Haus -- template render <template> | --from-file <PATH>
```
Evaluates a Jinja2 template using HA's `/api/template` endpoint, the same engine that runs in automations and templates in the UI.
Use it to catch Jinja bugs before deploying an automation.
- Inline: `template render "{{ states('sensor.temperature') }}"`
- From file: `template render --from-file ./my_template.j2`
- From stdin: `template render --from-file=-`

### log get — Show recent errors and warnings
```bash
dotnet run --project src/Haus -- log get [-n|--limit <COUNT>] [-l|--level <LEVEL>] [--with-trace]
```
Reads HA's in-memory `system_log` (the same buffer that powers Settings → System → Logs in the UI). Works on every install regardless of how HA is configured to write logs.
- `-n|--limit` — show only the most recent N entries
- `-l|--level` — filter by level: `debug`, `info`, `warning`, `error`, `critical`
- `--with-trace` — include exception stack traces

Newest entries first.

### logbook list — List logbook entries
```bash
dotnet run --project src/Haus -- logbook list [-e <ENTITY>] [-s <DURATION>] [-u <ISO>]
```
- `-e|--entity` — filter to a single entity (e.g. `light.kitchen`)
- `-s|--since` — how far back from `--until` to look. Duration shorthand: `30m`, `2h`, `1d`. Default: `1h`
- `-u|--until` — end timestamp (ISO 8601). Default: now

Useful for seeing "what just changed" in HA — automation triggers, state changes, and integration events with human-readable messages.

### history get — Get state history for an entity
```bash
dotnet run --project src/Haus -- history get <entity_id> [-s <DURATION>] [-u <ISO>] [--with-attributes] [--statistics <PERIOD>]
```
- `<entity_id>` — required, e.g. `device_tracker.unifi_express`
- `-s|--since` — how far back from `--until`. Default: `1h`
- `-u|--until` — end timestamp (ISO 8601). Default: now
- `--with-attributes` — include full state attributes (default omits them for compactness)
- `--statistics <PERIOD>` — use recorder statistics (mean/min/max/sum per period) instead of raw state changes. Period: `5minute`, `hour`, `day`, `week`, `month`. Useful when state changes are sparse because the sensor reports in coarse steps — statistics aggregate per period even when no state change was logged. Requires `state_class: measurement` on the sensor.

### config check — Validate Home Assistant configuration
```bash
dotnet run --project src/Haus -- config check
```
Calls `/api/config/core/check_config`. Exits 0 if valid, 1 if invalid. Requires admin auth.

### hass reload — Reload configuration without restarting
```bash
dotnet run --project src/Haus -- hass reload <domain>
```
`<domain>` is what to reload: a domain like `automation`, `script`, `scene`, `template`, `group`, `input_boolean`; `all` (reload everything reloadable); or `core` (core config). Maps to `<domain>.reload`, or `homeassistant.reload_all`/`reload_core_config` for `all`/`core`. **This is the "apply my change" step** — after editing an automation/script/template via haus, reload for it to take effect. Errors if the domain has no reload service.

### hass restart — Restart Home Assistant
```bash
dotnet run --project src/Haus -- hass restart
dotnet run --project src/Haus -- hass restart --wait [DURATION]
dotnet run --project src/Haus -- hass restart --force
```
Wraps `homeassistant.restart` and returns as soon as the restart is requested.
Home Assistant drops the connection while it shuts down.
haus treats that, or a 502/503/504 from a proxy, as a successful request.

It runs the configuration check first, as the UI does, and exits 1 without restarting if the check finds errors.
`--force` skips the check.

`--wait` blocks until Home Assistant reports `RUNNING` again and no config entry is in `setup_in_progress`, then prints how long that took.
It also lists the enabled entries that came up in `setup_error`, `setup_retry`, `migration_error` or `not_loaded`.
`--json` returns `elapsed_seconds` and `failed_entries`.
`--porcelain` prints the failed entries as TSV with the columns `ENTRY ID`, `DOMAIN`, `TITLE` and `STATE`.
It waits at most the duration given after `--wait` (e.g. `--wait 90s`), or `5m` without one.
If that runs out, it exits 1 and says which phase it got stuck in.

### hass stop — Stop Home Assistant
```bash
dotnet run --project src/Haus -- hass stop
```
Wraps `homeassistant.stop`. Like `restart`, it treats the dropped connection as success. On a Supervisor/OS install the supervisor restarts it. On a bare Container install it stays down.

### backup list — List backups
```bash
dotnet run --project src/Haus -- backup list
```
Uses the core backup API (works on any install, not just Supervisor). Columns: backup ID, name, date, HA version, size (MB), protected. Sorted newest first.

### backup get — Show backup manifest
```bash
dotnet run --project src/Haus -- backup get <backup_id>
```
Shows what the backup contains (HA version, database, add-ons, folders, storage agents). Use `--json` for the full manifest.

### backup create — Start a backup
```bash
dotnet run --project src/Haus -- backup create [--name <NAME>] [--partial]
```
Starts a backup on all configured storage agents and returns a job ID; **the backup runs in the background** — poll `backup list` for completion. `--partial` backs up Home Assistant config only (no database or add-ons), which is fast; the default is a full backup. Great as a pre-change safety step in scripts.

### backup delete — Delete a backup
```bash
dotnet run --project src/Haus -- backup delete <backup_id>
```

### statistics list — List long-term statistics
```bash
dotnet run --project src/Haus -- statistics list [-t|--type mean|sum]
```
Lists the statistics the recorder keeps (`recorder/list_statistic_ids`), with name, source, unit and whether each keeps a mean, a sum or both.
`--type` filters the list to statistics that keep a mean (measurements) or a sum (meters).
External statistics have a `<domain>:<name>` ID and a source other than `recorder`.

### statistics validate — Show statistics issues
```bash
dotnet run --project src/Haus -- statistics validate
```
Shows the same issues as Developer tools → Statistics (`recorder/validate_statistics`), one row per issue, with a short explanation and the issue's data.
`no_state` means the entity no longer exists, usually after an integration was removed.
Spook raises its `orphaned_statistics` repair for the same statistics.

### statistics clear — Delete long-term statistics
```bash
dotnet run --project src/Haus -- statistics clear <statistic_id>... [--orphaned] [-y|--yes]
dotnet run --project src/Haus -- statistics clear 'sensor.a1_mini_*'
dotnet run --project src/Haus -- statistics clear --orphaned --yes
```
Deletes the long-term statistics of the given IDs for good (`recorder/clear_statistics`).
`*` matches any characters and `?` matches one character, and patterns are matched against `statistics list`.
An ID or pattern that matches nothing is an error.
`--orphaned` adds every statistic that `statistics validate` reports as `no_state`.

In a terminal, it lists what it will delete and asks first.
Without a terminal, or with `--json` or `--porcelain`, it refuses unless `--yes` is given.

`--porcelain` prints the selected IDs, one per line, whether cleared or queued.

The recorder deletes in its own queue, and Home Assistant can stop waiting for it with `clear_statistics timed out`.
Haus then checks `statistics list` again and reports the statistics as cleared once they are gone.
If they still show up, it prints a warning, reports the deletion as queued, and exits with 0.

### marketplace — Custom integrations, cards and themes (HACS)
The Marketplace is HACS built into Home Assistant since 2026.11.
`hacs` is an alias for `marketplace`, and the commands also work with standalone HACS on older instances.
A `<repository>` is `owner/name` or the numeric repository ID, which Spook's repairs and the Marketplace's own URLs use.
Categories: `appdaemon`, `integration`, `plugin` (dashboard cards), `python_script`, `template`, `theme`.

```bash
dotnet run --project src/Haus -- marketplace list [--all] [-c|--category <CATEGORY>]
dotnet run --project src/Haus -- marketplace get <repository>
dotnet run --project src/Haus -- marketplace install <repository> [--version <TAG>] [--restart]
dotnet run --project src/Haus -- marketplace uninstall <repository> [--restart]
dotnet run --project src/Haus -- marketplace custom list
dotnet run --project src/Haus -- marketplace custom add <url> -c <CATEGORY>
dotnet run --project src/Haus -- marketplace custom delete <repository>
```
`list` shows the installed repositories with installed and available version, and marks available updates in yellow.
`--all` lists the whole catalog (thousands of entries), and `--category` filters the request to one category.
`get` adds the name, domain, custom flag, stars, description, update entity, local path, and whether pre-releases are shown.

`install` installs a repository, or updates an installed one to the latest release or to `--version`.
`uninstall` removes its files.
An integration only takes effect after a restart: `--restart` restarts Home Assistant right away, and without it the command says so.
To get rid of a custom integration completely, delete its entry with `integration delete` first, then `marketplace uninstall` it.

`custom add` adds a GitHub repository that is not in the catalog.
The Marketplace reports a failed add only in the log, so haus checks the list afterwards and fails if the repository did not show up (`haus log get` has the reason).
`custom delete` takes a custom repository off the list. An installed one has to be uninstalled first.

### completions script — Print a shell completion script
```bash
dotnet run --project src/Haus -- completions script <bash|fish|nushell|pwsh|zsh>
```
Prints a completion script for the shell to stdout, e.g. `haus completions script fish > ~/.config/fish/completions/haus.fish`. Without a shell it prints the script for the shell in `$SHELL`.

## Usage Notes

- Requires prior `haus login` or env vars `HASS_URL`/`HASS_TOKEN`
- A command line that does not parse or validate (unknown command or option, missing argument, invalid value) exits 255 before anything runs. A failure while running exits 1. With `--json`, both write `{"error": "..."}` to stderr
- A group of commands without a subcommand (`haus dashboard`) exits 255 and prints its commands on stderr
- Entity IDs follow `<domain>.<object_id>` format (e.g., `light.kitchen`, `automation.bedtime`)
- Home Assistant domains include: `automation`, `light`, `switch`, `sensor`, `binary_sensor`, `climate`, `cover`, `fan`, `media_player`, `vacuum`, `script`, `scene`, `input_boolean`, `input_number`, `input_select`, `input_text`, and more
- To control automations: use `automation toggle`, `service call automation.trigger --entity automation.<name>`, etc.
- Errors go to stderr — redirect with `2>/dev/null` when piping output
