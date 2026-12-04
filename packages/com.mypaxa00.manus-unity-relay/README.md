# Manus Unity CLI Relay (UPM package)

A sandboxed coding agent (Manus) runs in a different session from the one that owns
Unity: it cannot reach your licence, your installed Editors or an Editor you have open.
This package provisions a file-queue relay *inside the project* that runs as you, in your
interactive session, so `unity` CLI commands work exactly as they would from your own
terminal.

## Install

Add the package as a local dependency in `Packages/manifest.json`:

```json
"com.mypaxa00.manus-unity-relay": "file:../ManusPackages/com.mypaxa00.manus-unity-relay"
```

(the path is relative to `Packages/`). Unity imports it, and on the next domain reload
the relay folder and scripts are written automatically.

## What it creates

```
<project>/.manus-relay/
  UnityRelay.ps1        relay service (polls queue, writes responses)
  urc.ps1, urc.cmd      client: send one request, wait for the answer
  Start-Relay.cmd       start the relay in your session
  Stop-Relay.cmd        ask the relay to stop
  relay.config.json     allowed executables (created once, never overwritten)
  README.md             operator notes
  queue\ responses\ logs\ state\ archive\
```

Files are rewritten only when the package version changes (`provision.json` marker) or
when missing, so upgrading the package refreshes the scripts without touching your
`relay.config.json`.

## Menus

`Tools > Manus Unity CLI Relay`

- **Start Manus Unity CLI Relay** - hidden start, logs to `logs\relay.log`
- **Start Manus Unity CLI Relay (Console Window)** - visible window
- **Stop Manus Unity CLI Relay** - graceful stop via `state\relay.stop`
- **Restart Manus Unity CLI Relay**
- **Relay Status...** - heartbeat, pid, user, session
- **Open Relay Folder**, **Open Relay Log**
- **Copy Agent Command** - ready-to-run command for the agent skill
- **Re-create Relay Files** - force provisioning
- **Auto-start With Editor** - on by default; stores `ManusUnityRelay.AutoStart`

Override the folder with EditorPrefs `ManusUnityRelay.Root` or the
`UNITY_RELAY_ROOT` environment variable.

## Automation entry points

```text
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStart -quit
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStop -quit
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayProvision -quit
unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStatus -quit
```

## Using the relay

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .manus-relay\urc.ps1 -Quiet unity editors
powershell -NoProfile -ExecutionPolicy Bypass -File .manus-relay\urc.ps1 -Async unity build . --target StandaloneWindows64
powershell -NoProfile -ExecutionPolicy Bypass -File .manus-relay\urc.ps1 -Wait <jobId>
```

Health: `state\relay.status.json` older than 15 s means the relay is down.
The companion agent skill `unity-relay` wraps all of this behind one command.
