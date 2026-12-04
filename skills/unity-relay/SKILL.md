---
name: unity-relay
description: Runs every Unity CLI command, Editor launch and Unity Hub call through the Manus Unity Relay so it executes as the real user in their interactive session, where licensing, installed Editors and a running Editor are reachable. Use this BEFORE any `unity ...` command on this machine, whenever another skill (unity-cli, unity-pipeline, new-unity-project, build-*, etc.) tells you to run unity CLI commands, and when direct `unity` calls fail with "Can't reach the Unity licensing client", an empty `unity editors` list, exit 12 EDITOR_NOT_RUNNING, or an Editor that never appears.
---

# Unity Relay

A shell in this sandbox is a low-integrity AppContainer: it cannot reach the Unity
licensing client, sees no installed Editors and cannot drive an open Editor. The
relay (`UnityRelay.ps1`) runs in the user's own session under their account and
executes Unity commands for you through a file queue on `J:`.

**Never run `unity` directly from the sandbox.** Replace every `unity <args>` with
the relay wrapper:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<skill>/scripts/unity-relay.ps1" <args>
```

`<skill>` is this skill's directory. Arguments are passed to the Unity CLI
verbatim; stdout, stderr and the exit code come back unchanged, so parse
`--format json` output exactly as the unity-cli skill describes.

## Step 0 - confirm the relay is alive

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<skill>/scripts/unity-relay.ps1" --version
```

`1.1.0` (or another version) means it works. Exit code `3` means the relay is not
running: ask the user to double-click `Start-Relay.cmd` in
`J:\UnityProjects\HoriInputTest\.manus-relay\` (or run `Install-Autostart.ps1`
once so it starts at every logon). Do not try to start it from the sandbox - a
relay started here runs with the sandbox's restricted token and is useless.
Do not silently fall back to running `unity` directly.

## Command mapping

| Intent | Wrapper call |
| --- | --- |
| any CLI command | `... unity-relay.ps1 <command> <args>` |
| machine-readable output | `... unity-relay.ps1 <command> --format json` |
| long job (build, test, import, project open) | `... unity-relay.ps1 -Async build . --target StandaloneWindows64` then `-Wait <jobId>` |
| bound a slow command | `... unity-relay.ps1 -Timeout 1800 test . -runTests` |
| project-scoped command | add `-Cwd J:\UnityProjects\MyProject` |
| UAC-elevated command (Editor install, module install) | add `-Elevated` |
| raw JSON envelope | add `-Json` |

Wrapper options: `-Async`, `-Wait <id>`, `-Timeout <s>`, `-Cwd <dir>`,
`-Elevated`, `-Json`, `-RelayRoot <dir>`. They are consumed by the wrapper and
never reach Unity, so `-Async build .` becomes `unity build .` in async mode.
Anything else is Unity's own flag.

`-Async` prints a job id and a live log path; collect it with
`-Wait <jobId>` (add `-Timeout` to bound the wait). Use `-Async` for anything
that can run longer than about two minutes, because a synchronous request blocks
the relay queue.

## Other relay targets

The wrapper always targets the Unity CLI. To start an Editor, the Hub, or the
licensing client, call the client directly and name the target:

```powershell
$c = "J:\UnityProjects\HoriInputTest\.manus-relay\urc.ps1"
powershell -NoProfile -ExecutionPolicy Bypass -File $c -Async editor -projectPath J:\UnityProjects\HoriInputTest
powershell -NoProfile -ExecutionPolicy Bypass -File $c -Quiet status     # relay health, aliases, active jobs
```

Targets: `unity` (CLI), `editor` / `editor63` (6000.3.23f1), `editor66`
(6000.6.8f1), `licensing`, or any path matching `allowRawPaths` in
`relay.config.json`.

## Working directory

The relay runs the command in the client's current directory, which is the same
real path the sandbox sees, so project-relative commands work as usual. Pass
`-Cwd` when the sandbox cwd is a copy, a temp dir, or outside the project -
Editor-driving commands resolve the target Editor by project path.

## When something fails

| Symptom | Meaning / action |
| --- | --- |
| exit `3`, "Relay is not running" | User must start `Start-Relay.cmd` |
| exit `3`, "relay-gone" while waiting | Relay window was closed; ask the user to restart it |
| "Unknown target 'x'" | Only the listed aliases exist; add an alias in `relay.config.json` or use a whitelisted raw path |
| "Raw path not allowed" | Path is outside `allowRawPaths`; ask the user to add it |
| exit `4` | Client timeout; re-run with a larger `-Timeout`, or use `-Async` |
| exit `12` from `unity command` | No Editor answers - start one through the relay, check `unity status` for Safe Mode |
| empty `unity editors` | The CLI is talking to the wrong environment - you bypassed the relay |
| `Timed out after Ns; process killed` | The relay killed it; use `-Async` |

Unity exit codes, notifications (`CLI_UPDATE_AVAILABLE`, `PLUGIN_UPDATE_AVAILABLE`)
and every other CLI convention stay exactly as the unity-cli skill documents
them. Surface notifications to the user; never run `unity self-update` or any
`requiresUserApproval` remediation on your own.

## Files

- `scripts/unity-relay.ps1` - the wrapper (finds the relay root, forwards args).
- `references/relay-reference.md` - protocol, config keys, aliases, adding
  targets, security model, logs. Read it when you need to extend the relay.
- Relay itself: `J:\UnityProjects\HoriInputTest\.manus-relay\` (`README.md`,
  `relay.config.json`, `urc.ps1`, `UnityRelay.ps1`).
