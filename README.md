# Manus Unity CLI Relay

A Unity package plus companion agent skill that let a sandboxed coding agent (Manus) drive
Unity CLI commands, Editors and licensing **as the logged-in user, in their own session**.

The agent shell normally runs in a separate low-integrity session: it cannot see the Unity
licensing client, the installed Editors, or an Editor you already have open. This package
provisions a small PowerShell relay inside the project (`<project>/.manus-relay`) that runs
in your interactive session and executes whitelisted commands on the agent's behalf through
a file queue. You get the menus to start, stop and inspect it.

## Install

### From this Git repository (recommended)

Add the package to `Packages/manifest.json` of any Unity project (Unity 2021.3 or newer):

```json
"com.mypaxa00.manus-unity-relay": "https://github.com/mypaxa00/manus-unity-relay.git?path=/packages/com.mypaxa00.manus-unity-relay#v1.0.1"
```

Or through the Package Manager UI: **+ > Add package from git URL...** and paste

```text
https://github.com/mypaxa00/manus-unity-relay.git?path=/packages/com.mypaxa00.manus-unity-relay#v1.0.1
```

Pin the `#v1.0.1` tag so every teammate gets the same version; drop the tag to track `main`.

### From a local copy

If the repository is cloned next to your project, a relative path also works:

```json
"com.mypaxa00.manus-unity-relay": "file:../manus-unity-relay/packages/com.mypaxa00.manus-unity-relay"
```

## What happens after import

On the next domain reload the package writes into `<project>/.manus-relay`:

```text
UnityRelay.ps1        relay service (polls queue\, writes responses\)
urc.ps1 / urc.cmd     client: send one request, wait for the answer
Start-Relay.cmd       start the relay from your own session
Stop-Relay.cmd        ask the relay to stop
relay.config.json     whitelist of executables (created once, never overwritten)
README.md             operator notes
queue\ responses\ logs\ state\ archive\
```

Files are refreshed only when the package version changes or a file is missing, so your
`relay.config.json` edits survive upgrades. Use **Tools > Manus Unity CLI Relay > Re-create
Relay Files** to force a refresh.

## Menus

`Tools > Manus Unity CLI Relay`

| Item | Effect |
| --- | --- |
| Start Manus Unity CLI Relay | Starts hidden, logs to `logs\relay.log` |
| Start Manus Unity CLI Relay (Console Window) | Same, visible window |
| Stop Manus Unity CLI Relay | Graceful stop through `state\relay.stop` |
| Restart Manus Unity CLI Relay | Stop, then start |
| Relay Status... | Heartbeat, pid, user, session |
| Open Relay Folder / Open Relay Log | Explorer shortcuts |
| Copy Agent Command | Ready-to-run relay command with this project's path |
| Re-create Relay Files | Force re-provisioning |
| Auto-start With Editor | Start on Editor load (on by default) |

## Requirements

- Windows with PowerShell 5.1 or newer.
- Unity 2021.3+; the Unity CLI (`unity.exe`) is used by the agent, not required to install.
- The relay runs as **you**, so licensing, editors and any open Editor are reachable.

## Using it

With the relay running, an agent (or you) can send a request:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .manus-relay\urc.ps1 -Quiet unity editors
powershell -NoProfile -ExecutionPolicy Bypass -File .manus-relay\urc.ps1 -Async unity build . --target StandaloneWindows64
powershell -NoProfile -ExecutionPolicy Bypass -File .manus-relay\urc.ps1 -Wait <jobId>
```

Health: `state\relay.status.json` older than 15 seconds means the relay is down.
Exit codes: 0 success, 3 relay down, 4 client timeout, 5 relay error, otherwise the child's own code.

### Notes

- `unity run <project> ... -quit` spawns a *new* batch Editor and fails while you have the
  project open. Use `unity command ...` against the connected Editor instead
  (`unity status` lists connected Editors and their ports).
- When the relay is down you cannot reach the Start menu through the relay: start it from the
  Tools menu yourself, run `Start-Relay.cmd`, or let the Editor's auto-start run on any
  domain reload.

## Repository layout

```text
packages/com.mypaxa00.manus-unity-relay/   the UPM package (this is what you install)
skills/unity-relay/                        agent skill that routes Unity CLI through the relay
docs/INSTALL.md                            step-by-step install and verification
```

## Agent skill

`skills/unity-relay` teaches a Manus agent to route every Unity CLI call through the relay
(`scripts/unity-relay.ps1`) instead of calling `unity.exe` directly. Copy it into your
agent's skill directory if you use one.

## Versioning

Releases are Git tags (`v1.0.1`, `v1.1.0`, ...) that point at a commit where the package
`version` field in `packages/com.mypaxa00.manus-unity-relay/package.json` matches the tag.
Bump the package version and add a tag for every release.

## License

MIT - see [LICENSE](LICENSE).
