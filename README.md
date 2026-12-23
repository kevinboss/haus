<p align="center">
  <img src="docs/icon.png" width="120" alt="Haus logo">
</p>

<h1 align="center">Haus</h1>

<p align="center">
  Scriptable command-line interface for <a href="https://www.home-assistant.io/">Home Assistant</a>.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-512BD4?logo=dotnet&logoColor=white" alt=".NET">
  <a href="https://github.com/kevinboss/maple"><img src="https://img.shields.io/scoop/v/haus?bucket=https://github.com/kevinboss/maple" alt="Scoop"></a>
  <a href="https://aur.archlinux.org/packages/haus-bin"><img src="https://img.shields.io/aur/version/haus-bin?label=AUR" alt="AUR"></a>
  <a href="https://github.com/microsoft/winget-pkgs/tree/master/manifests/k/kevinboss/haus"><img src="https://img.shields.io/badge/winget-kevinboss.haus-0078D4?logo=windows&logoColor=white" alt="winget"></a>
  <a href="https://github.com/kevinboss/haus/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/kevinboss/haus/ci.yml?label=CI" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/kevinboss/haus" alt="License"></a>
  <a href="https://github.com/kevinboss/heartbeat"><img src="https://raw.githubusercontent.com/kevinboss/heartbeat/main/badges/kevinboss_haus.svg" alt="Heartbeat"></a>
</p>

> I build this project with AI coding tools. I own the design, read selected parts of the implementation, and test every change thoroughly before it ships.

<p align="center">
  <img src="docs/haus-demo.gif" alt="haus demo">
</p>

Haus is a scriptable command-line client for Home Assistant built on .NET.
From your terminal, you can inspect entity states, call services, edit automations and dashboards, manage registries and integrations, read logs or history, clean up long-term statistics, and manage Marketplace (HACS) repositories.

It authenticates via OAuth2 browser login or `HASS_URL` and `HASS_TOKEN`, talking directly to the Home Assistant REST and WebSocket APIs.

Every command prints human-readable output by default, `--json` for structured output, or `--porcelain` for tab-separated text.
Tables fit the terminal width (or `COLUMNS`) and cut long cells with `…`.
When the terminal is too narrow for a readable table, each row is shown as a block of labelled lines instead.
`--wide` shows long cells in full.

## Install

Windows (Winget):

```powershell
winget install kevinboss.haus
```

Windows (Scoop):

```powershell
scoop bucket add maple 'https://github.com/kevinboss/maple.git'
scoop install haus
```

Arch Linux (AUR):

```bash
yay -S haus-bin
```

Or download a Windows or Linux x64 binary from the
[releases page](https://github.com/kevinboss/haus/releases) and put it on your
`PATH`.

## Quick start

```bash
haus login                                              # Sign in via OAuth2
haus login --no-browser                                 # Sign in over SSH
haus state list                                         # List entity states
haus state get light.kitchen --json                     # Get state as JSON
haus service call light.turn_on --entity light.kitchen  # Call a service
haus log get --limit 10                                 # Show recent logs
haus state list --porcelain | grep automation           # Pipe tab output
```

See the [command reference](docs/commands.md) for all commands, options, and
the Claude Code skill.

## Shell completion

`haus completions script <shell>` prints a completion script for bash, zsh,
fish, PowerShell or Nushell. For fish, for example:

```bash
haus completions script fish > ~/.config/fish/completions/haus.fish
```

## AI coding agents

`haus skill install` adds a skill that teaches Claude Code, agy or pi every haus command and its output.
It installs for the agent it runs in, or for the one named with `--agent`.
When an agent runs haus without the skill, or with an older copy, haus prints one tip on stderr per session.

## How to contribute

See [CONTRIBUTING.md](CONTRIBUTING.md) for build prerequisites (.NET 11 SDK),
project layout, test commands, and pull request guidelines.
