# com.mypaxa00.manus-unity-relay - reference

Repository: `https://github.com/mypaxa00/manus-unity-relay`
Package path: `packages/com.mypaxa00.manus-unity-relay`
Current tag: `v1.0.1`

## What it creates

On every domain reload the Editor assembly provisions `<project>/.manus-relay`:

```text
UnityRelay.ps1      relay service (queue\ -> responses\)
urc.ps1 / urc.cmd   client (one request, waits for the answer)
Start-Relay.cmd     start from the user's own session
Stop-Relay.cmd      graceful stop
relay.config.json   executable whitelist (created once, never overwritten)
README.md           operator notes
provision.json      version marker {"version": "1.0.1"}
queue\ responses\ logs\ state\ archive\
```

Rules that matter when debugging:

- Files are rewritten only when missing or when `provision.json` has a different package
  version. `relay.config.json` is only created, never overwritten.
- Root folder override: EditorPrefs `ManusUnityRelay.Root` or the `UNITY_RELAY_ROOT`
  environment variable. Default is `<project>/.manus-relay`.
- Auto-start lives in EditorPrefs `ManusUnityRelay.AutoStart` (default `true`).
- The package is Editor-only (`Manus.UnityRelay.Editor.asmdef`), namespace
  `Manus.UnityRelay.Editor`, so it never ships in a build.

## Menus (Tools > Manus Unity CLI Relay)

Start Manus Unity CLI Relay, Start (Console Window), Stop, Restart, Relay Status...,
Open Relay Folder, Open Relay Log, Copy Agent Command, Re-create Relay Files,
Auto-start With Editor (checkmark).

## Automation entry points

```text
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayProvision -quit
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStart -quit
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStop -quit
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStatus -quit
```

These need a batch-mode Editor (no other Editor open for that project).

## Health and client

- Heartbeat: `.manus-relay\state\relay.status.json`, rewritten at least once per second;
  older than 15 s means down. Fields include `pid`, `phase`, `user`, `sessionId`.
- Single instance per folder via `state\relay.lock`; stop through `state\relay.stop`.
- Client: `urc.cmd [-Quiet] [-Async] [-Wait <id>] [-Timeout <s>] [-Elevated] <alias> <args>`.
  Exit codes: child's own code, 3 relay down, 4 client timeout, 5 relay error.
- Only executables in `relay.config.json` (`aliases`, `allowRawPaths`) may run.

## Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| Unity rejects manifest: "Non-whitespace before {", char 65279 | UTF-8 BOM in `Packages/manifest.json` | Rewrite the file without a BOM |
| Package listed but no menus | Compile errors in the Editor assembly | Check the Console, then `unity recompile` |
| `Relay is not running (stale heartbeat)` | Relay stopped, machine slept, or crash | Ask the user to start it from the Tools menu |
| `unity status` exits 12 | No Editor open for the project | Open it, or use `unity run` |
| `unity run` reports another instance has the project open | `run` spawns a new batch Editor | Use `unity command ...` against the open Editor |
| Heartbeat fresh, requests time out | Relay wedged (long job, sleep) | Ask the user to restart it |
| Git URL install fails | Tag or path wrong, or private repo without credentials | Verify `<repo>#v1.0.1` and `?path=/packages/com.mypaxa00.manus-unity-relay` |

## Agent-side wrapper

The `unity-relay` skill wraps `urc.ps1` as
`C:\Users\<user>\.manus\user-skills\unity-relay\scripts\unity-relay.ps1`, which discovers
the relay root by walking up from the current directory.
