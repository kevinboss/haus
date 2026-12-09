---
name: commit
description: Create a conventional commit for staged and unstaged changes
user-invocable: true
---

# Commit Skill

## 1. Gather context
Run these in parallel:
- `git status` (never use `-uall`)
- `git diff` and `git diff --cached` to see all changes
- `git log --oneline -10` to match existing commit style

## 2. Stage files
- Stage relevant files by name — never use `git add -A` or `git add .`
- Never stage files that may contain secrets (`.env`, tokens, credentials)

## 3. Propose commits
- If changes span multiple logical units, propose splitting into separate commits
- Show the user a numbered list of proposed commits with: message, files, and rationale
- Wait for user approval before proceeding

## 4. Write a conventional commit message

Format: `<type>(<scope>): <short description>`

**Types:**
- `feat` — new feature or capability
- `fix` — bug fix
- `refactor` — code change that neither fixes a bug nor adds a feature
- `docs` — documentation only
- `style` — formatting, whitespace, no code change
- `test` — adding or updating tests
- `chore` — build config, dependencies, tooling
- `perf` — performance improvement
- `ci` — CI/CD pipeline changes

**Scopes (project-specific):**
- `auth` — OAuth2 PKCE, token storage, browser helper
- `connection` — HassWSApi wrapper, REST client, connection state
- `state` — state list/get/set/delete commands
- `service` — service list/call commands
- `event` — event list/fire commands
- `device` — device registry list/get/update commands
- `entity` — entity registry list/get/rename/rename-id/update/delete commands
- `area` — area registry list/get/create/update/delete commands
- `label` — label registry list/get/create/update/delete + assign/remove commands
- `automation` — automation get/toggle/create/update/delete commands
- `script` — script get/create/update/delete commands
- `scene` — scene list/get/create/update/delete/activate commands
- `zone` — zone list/get/update commands
- `integration` — integration list/get/configure/reload/enable/disable/remove/reauth/reconfigure commands (config-entry lifecycle + flows)
- `dashboard` — Lovelace dashboard list/get/create/update/delete + config get/save commands
- `update` — update list command (Home Assistant update entities)
- `log` — error log command
- `logbook` — logbook list command
- `history` — state history command
- `config` — DI registration, hosting setup, config check command
- `hass` — hass lifecycle commands (restart/stop/reload)
- `backup` — backup list/get/create/delete commands (core backup API)
- `repair` — repair issue list/get/fix/ignore/unignore commands (HA repairs / issue registry)
- `search` — search related command
- `app` — app list/get/configure/start/stop/restart commands (Supervisor apps)
- `matter` — matter commission command
- `skill` — skill install command

Scope is optional — omit if the change spans many areas.

**Rules:**
- Subject line ONLY — nothing else after it
- Subject line under 72 characters
- Imperative mood ("add", not "added" or "adds")
- No period at the end of the subject

## 5. Commit
```bash
git commit -m "type(scope): subject line here"
```

## 6. Verify
Run `git status` after committing to confirm success.

## Important
- NEVER amend unless explicitly asked — always create new commits
- NEVER push unless explicitly asked
- If a pre-commit hook fails, fix the issue and create a NEW commit (do not amend)
