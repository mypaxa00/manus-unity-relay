# Manus Unity Relay (provisioned by com.mypaxa00.manus-unity-relay)

This folder is created and maintained by the `com.mypaxa00.manus-unity-relay` Unity package.
Do not edit `UnityRelay.ps1` or `urc.ps1` here: the package rewrites them whenever its
version changes. Put local changes in `relay.config.json` instead - the package only
creates that file, it never overwrites an existing one.

## Menus

`Tools > Manus Unity CLI Relay`

| Item | Effect |
| --- | --- |
| Start Manus Unity CLI Relay | Starts the relay hidden, logging to `logs\relay.log` |
| Start Manus Unity CLI Relay (Console Window) | Same, with a visible window |
| Stop Manus Unity CLI Relay | Writes `state\relay.stop`; the relay exits within a second |
| Restart Manus Unity CLI Relay | Stop, then start |
| Relay Status... | Heartbeat, pid, user, session |
| Open Relay Folder / Open Relay Log | Explorer shortcuts |
| Copy Agent Command | Copies a ready-to-run relay command with this folder's path |
| Re-create Relay Files | Rewrites every provisioned file |
| Auto-start With Editor | Starts the relay on Editor load (default on) |

## What runs here

`UnityRelay.ps1` is a PowerShell service. It polls `queue\` for JSON requests and writes
results to `responses\`, executing only the executables named in `relay.config.json`
(`aliases`) or matching `allowRawPaths`. A sandboxed agent can write requests and read
answers without ever touching your session, your licence or a running Editor.

`urc.ps1` (client) sends one request and waits for its answer:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File urc.ps1 -Quiet unity status --format json
powershell -NoProfile -ExecutionPolicy Bypass -File urc.ps1 -Async unity build . --target StandaloneWindows64
powershell -NoProfile -ExecutionPolicy Bypass -File urc.ps1 -Wait <jobId>
```

Options: `-Timeout <s>`, `-Async`, `-Wait <id>`, `-Elevated`, `-Cwd <dir>`,
`-Env "K=V"`, `-Json`, `-Quiet`, `-Status`. Exit codes are the child's own
(3 = relay down, 4 = client timeout, 5 = relay error).

## Folders

`queue` requests in, `responses` results out, `logs` per-job output and `relay.log`,
`archive` processed requests, `state` heartbeat / lock / stop flag.

## Health

`state\relay.status.json` is rewritten at least once per second. Older than 15 seconds
means the relay is down. `state\relay.lock` keeps a second relay from starting on the
same folder.
