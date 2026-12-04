# Unity Relay reference

Read this when the wrapper misbehaves or when you need to extend the relay
(new alias, new executable, a different relay root).

## How a call travels

```
wrapper -> urc.ps1 -Quiet ... -RelayRoot <root> unity <args>
        -> <root>\queue\<id>.json          (request)
        -> UnityRelay.ps1 in the user's session executes it
        -> <root>\responses\<id>.json      (response)
```

Each response carries `state` (`running` / `finished`), `ok`, `exitCode`,
`stdout`, `stderr`, `durationMs`, `pid`, `logPath`, `error`. Raw output of every
job is kept in `<root>\logs\<id>.out|.err|.exit`; processed requests move to
`<root>\archive\`. Relay events go to `<root>\logs\relay.log`.

## Health and lifecycle

- `<root>\state\relay.status.json` - heartbeat (pid, user, session, aliases,
  active jobs), rewritten at least once per second. Older than 15 s means the
  relay is down.
- `<root>\state\relay.lock` - single-instance lock. Starting a second relay on
  the same root prints "Another relay is already running" and exits.
- `<root>\state\relay.stop` - create this file (or run `Stop-Relay.cmd`) to make
  the relay exit within a second.
- `Start-Relay.cmd` starts it; `Install-Autostart.ps1` registers a per-user
  logon task (`-Remove` deletes it); `Test-Relay.cmd` runs seven checks.
- Only the user can start a usable relay: started from the sandbox it inherits
  the restricted token and cannot reach licensing.

## Client options (urc.ps1)

`-Timeout <s>`, `-Async`, `-Wait <id>`, `-Elevated`, `-Cwd <dir>`,
`-Env "K=V;K2=V2"`, `-RelayRoot <dir>`, `-Json`, `-Quiet`, `-Status`, `--`.
Parsing stops at the first non-option token: everything from there on is the
child command. `-Async` and `-Elevated` cannot be combined.

Client exit codes: child exit code, `3` relay down / gone, `4` client timeout,
`5` relay error or bad request.

## Protocol kinds

`urc.ps1 status` and `ping` are protocol requests, not executables. Sending a
raw JSON file into `queue\` also works:

```json
{ "id": "my-1", "kind": "exec", "target": "unity", "args": ["status", "--format", "json"],
  "cwd": "J:\\UnityProjects\\HoriInputTest", "timeoutSec": 300, "async": false,
  "elevated": false, "env": {} }
```

`kind: kill` with `target: <jobId>` or `pid: <n>` stops a job; `kind: stop`
shuts the relay down.

## relay.config.json

```json
{
  "pollMs": 250,
  "defaultTimeoutSec": 300,
  "maxResponseChars": 400000,
  "allowElevated": true,
  "aliases": { "unity": "C:\\...\\unity.exe", "editor63": "C:\\...\\Unity.exe" },
  "allowRawPaths": ["C:\\Users\\VITALIK\\Documents\\UnityEditors\\*"]
}
```

- `aliases` map a short name to an executable. Keys are case-insensitive; values
  are absolute paths. Editors found in the uninstall registry are added
  automatically as `editor-<version>` when missing. Aliases are resolved at
  startup, so restart the relay after editing.
- `allowRawPaths` are wildcard patterns that may be passed as a target directly.
- Responses are truncated at `maxResponseChars`; the full text stays in the log
  file, which the response names in `logPath`.

## Adding a target

1. Edit `aliases` in `relay.config.json` (or add a wildcard to `allowRawPaths`).
2. Restart the relay (`Stop-Relay.cmd`, then `Start-Relay.cmd`) so it reloads.
3. Verify with `urc.ps1 -Quiet status`, which prints the resolved aliases.

## Limits and behaviour

- A synchronous request blocks the queue until it finishes; use `-Async` for
  builds, imports, tests and Editor sessions.
- `-Elevated` runs through UAC: the prompt appears on the user's desktop and a
  declined prompt is reported as an error. Async plus elevated is rejected.
- Child output is decoded as UTF-8, falling back to the system OEM code page.
- Requests and responses live on a normal drive so both the sandboxed agent and
  the user's session can read them; the relay tries to label `queue\`,
  `responses\` and `logs\` Low integrity so the sandbox can always write
  requests and read results. A warning in `relay.log` about the integrity level
  is harmless when the folder ACL already allows it.
- Nothing listens on a socket: the relay only executes what appears in `queue\`,
  and only targets that resolve to a configured alias or whitelisted path.
