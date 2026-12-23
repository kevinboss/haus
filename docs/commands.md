# Command reference

All commands support `--json` for structured output and `--porcelain` for plain
tab-separated text. Data is written to stdout and errors to stderr.

![haus demo](haus-demo.gif)

## Authentication and connectivity

Authenticate with Home Assistant via OAuth2 browser login, or set `HASS_URL`
and `HASS_TOKEN` in your environment. `haus login` defaults to `HASS_URL` or
`http://homeassistant.local:8123` and saves tokens in your user application
data directory under `haus/tokens.json`.

```bash
haus login [url]
haus login [url] --no-browser
haus status
```

`--no-browser` prints the login URL instead of opening a browser, so you can log in from another device such as your phone.
haus accepts the redirect URL (`http://localhost:18123/?code=…&state=…`) pasted on stdin while still listening for the local redirect.
Whichever arrives first completes the login.

haus switches to `--no-browser` by itself when `SSH_CONNECTION` is set, when Linux has neither `DISPLAY` nor `WAYLAND_DISPLAY`, or when it cannot open a browser.

## States, services, events, and templates

Inspect or modify entity states, list and call services, fire custom events,
and evaluate Jinja2 templates against the current Home Assistant state:

```bash
haus state list
haus state get light.kitchen
haus state set sensor.custom "42" --attributes '{"unit_of_measurement":"°C"}'
haus state delete sensor.custom

haus service list
haus service call light.turn_on --entity light.kitchen
haus service call light.turn_on --data '{"entity_id":"light.bedroom","brightness":200}'
haus service call notify.mobile_app --from-file payload.json

haus event list
haus event fire my_event --data '{"key":"value"}'

haus template render "{{ states('sensor.temperature') }}"
haus template render --from-file ./my_template.j2
```

Commands that accept `--from-file <PATH>` also accept `--from-file=-` to read
from stdin.

## Automations, scripts, and scenes

Manage automations, inspect execution traces, and create or update JSON
configurations from files (which avoids shell-quoting Jinja):

```bash
haus automation list
haus automation get automation.morning_routine
haus automation trace automation.morning_routine --last
haus automation toggle automation.morning_routine
haus automation enable automation.morning_routine
haus automation disable automation.morning_routine
haus automation create --from-file morning.json
haus automation update automation.morning_routine --from-file morning.json
haus automation delete automation.old_routine
```

Create and manage reusable scripts (for example, fanning out notifications to
multiple phones):

```bash
haus script list
haus script get script.notify_all_phones
haus script create --object-id notify_all_phones --from-file notify_all.json
haus script update script.notify_all_phones --from-file notify_all.json
haus script delete script.old_routine
```

Manage scenes and activate them:

```bash
haus scene list
haus scene get scene.evening
haus scene create --from-file evening.json
haus scene update scene.evening --from-file evening.json
haus scene delete scene.evening
haus scene activate scene.evening --transition 2
```

## Dashboards

List Lovelace dashboards, manage storage-mode dashboard metadata, and dump or
save view configurations as JSON:

```bash
haus dashboard list
haus dashboard get lovelace
haus dashboard create --url-path my-dashboard --title "My Dashboard"
haus dashboard update my-dashboard --title "Home" --sidebar show
haus dashboard delete my-dashboard
haus dashboard config get my-dashboard --json > config.json
haus dashboard config save my-dashboard --from-file config.json
```

## Registries, helpers, and zones

List and update the entity registry (including disabled and hidden entities),
devices, areas (Settings -> Areas & Zones), labels, UI helpers, and geofence
zones:

```bash
haus entity list
haus entity get sensor.unused
haus entity update sensor.temp_123 --name "Living Room Temperature"
haus search related automation.old_name
haus entity update automation.old_name --new-id automation.new_name
haus entity disable sensor.unused
haus entity enable sensor.unused
haus entity hide sensor.unused
haus entity show sensor.unused
haus entity delete sensor.unused

haus device list
haus device get <device_id>
haus device update <device_id> --area living_room
haus device disable <device_id>
haus device enable <device_id>

haus area list
haus area get living_room
haus area create --name "Living Room" --icon mdi:sofa
haus area update living_room --floor ground_floor
haus area delete living_room

haus label list
haus label get critical
haus label create --name "Critical" --color red --icon mdi:alert
haus label update critical --description "Safety sensors"
haus label assign critical --entity sensor.front_door --device <device_id> --area garage
haus label remove critical --area garage
haus label delete critical

haus helper list
haus helper get input_boolean.bedtime_lock
haus helper create boolean --name "Bedtime lock" --object-id bedtime_lock
haus helper update input_boolean.bedtime_lock --data '{"name": "Night lock"}'
haus helper delete input_boolean.bedtime_lock

haus zone list
haus zone get zone.home
haus zone create --name "Work" --lat 47.3769 --lng 8.5417 --radius 150
haus zone update zone.home --radius 100
haus zone delete zone.work
```

Other helper kinds under `helper create` are `text`, `number`, `select`,
`datetime`, `counter`, and `timer`.

## Integrations and repairs

List integration config entries, inspect their options schema, submit options,
reload or toggle entries, finish pending reauth flows, reconfigure connections,
and download redacted diagnostics.
`integration configure` without input asks for each field in a terminal, and
`--start` with `--flow <FLOW_ID>` goes through a multi-step options flow one
step per call:

```bash
haus integration list
haus integration get 01KKCVMQESC1RV1YQ39ANVHT78
haus integration add template --start
haus integration configure 01KKCVMQESC1RV1YQ39ANVHT78 --data '{"notify": []}'
haus integration configure 01KKCVMQESC1RV1YQ39ANVHT78
haus integration configure 01KKCVMQESC1RV1YQ39ANVHT78 --start
haus integration reload 01KKCVMQESC1RV1YQ39ANVHT78
haus integration disable 01KKCVMQESC1RV1YQ39ANVHT78
haus integration enable 01KKCVMQESC1RV1YQ39ANVHT78
haus integration reauth 01K68HW3ZFF0B0X3XQ0ZZKNYJP
haus integration reconfigure 01K68HW3ZFF0B0X3XQ0ZZKNYJP
haus integration diagnostics 01KKCVMQESC1RV1YQ39ANVHT78 --json
haus integration delete 01KKCVMQESC1RV1YQ39ANVHT78
```

Inspect and resolve issues under Settings -> Repairs. Confirm-only repairs
apply immediately; flows that require input print their fields when run without
`--data`:

```bash
haus repair list
haus repair get spook empty_areas_toilet
haus repair fix spook empty_areas_toilet
haus repair ignore spook empty_areas_toilet
haus repair unignore spook empty_areas_toilet
```

Pair a new Matter device with the `MT:` payload from its QR code or its numeric pairing code.
It onboards over Bluetooth unless you pass `--network-only` for a device already shared from another controller:

```bash
haus matter commission MT:Y.K9042C00KA0648G00
haus matter commission 3497-011-2332
haus matter commission 3497-011-2332 --network-only
```

## Logs, logbook, and history

Check recent system log entries, see what changed in the logbook, and query
entity state history or recorder statistics:

```bash
haus log get --limit 10
haus log get --level error --with-trace

haus logbook list
haus logbook list --entity automation.morning_routine --since 1d

haus history get device_tracker.phone --since 6h
haus history get sensor.temperature --since 7d --statistics hour
```

## System, updates, and backups

Validate configuration, reload domains without a full restart, restart or stop
Home Assistant, install updates, and manage backups:

```bash
haus config check
haus hass reload automation
haus hass restart
haus hass stop

haus update list
haus update install update.home_assistant_core_update

haus backup list
haus backup get <backup_id>
haus backup create --partial
haus backup delete <backup_id>
```

Manage apps (Settings -> Apps) on installations with the Supervisor.
`app configure` changes only the options you pass and keeps the rest.
Restart the app afterwards so it picks them up:

```bash
haus app list
haus app get core_matter_server
haus app configure core_matter_server --data '{"log_level": "debug"}'
haus app restart core_matter_server
haus app stop core_matter_server
haus app start core_matter_server
```

Updates for apps go through `haus update install` like any other update entity.

## Claude Code skill and scripting

Haus embeds a skill file that tells Claude Code how to invoke `haus` with
`--json` and `--porcelain` output. Install it into
`~/.claude/skills/haus/SKILL.md` (pass `--force` to overwrite an existing
file):

```bash
haus skill install
```

Print a completion script for bash, zsh, fish, PowerShell or Nushell:

```bash
haus completions script fish > ~/.config/fish/completions/haus.fish
```

Use `--porcelain` and `--json` for shell pipelines:

```bash
haus state list --porcelain | grep automation
haus state get sensor.temp --json
```
