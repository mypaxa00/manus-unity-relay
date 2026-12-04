---
name: unity-relay-setup
description: Installs the Manus Unity CLI Relay package (com.mypaxa00.manus-unity-relay from https://github.com/mypaxa00/manus-unity-relay) into a Unity project when it is missing, and otherwise reports whether the relay is running so the user can be asked to start it. Use when the unity-relay skill cannot reach a relay, when .manus-relay is absent, when a project has never had the relay installed, or when the user asks to set up, repair or remove the relay package in a project.
---

# Unity Relay Setup

The `unity-relay` skill needs two things in a project: the package
`com.mypaxa00.manus-unity-relay` in `Packages/manifest.json`, and a relay process running
in the user's session. This skill checks both, installs the package when it is missing,
and otherwise tells the user to start the relay - it never starts the relay itself.

## Step 1 - Check

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<skill>/scripts/relay-setup.ps1" -ProjectPath "<project>"
```

Output is JSON. Decide from `action` and the exit code:

| exit | action | meaning | do this |
| --- | --- | --- | --- |
| 3 | `install` | package not in the manifest | Step 2 |
| 2 | `ask-user-to-start` | installed, no live heartbeat | Step 3 |
| 2 | `ask-user-to-restart` | heartbeat fresh but no answer | Step 3 (restart) |
| 0 | `ready` | relay answers requests | continue with `unity-relay` |
| 0 | `already-installed` | manifest already has the exact URL | Step 3 if not running |

Fields: `installed`, `installedSource` (`git`/`file`/`other`), `provisioned` (does
`.manus-relay\provision.json` exist), `relayRunning`, `relayReachable`, `relayPid`.

A `file:` entry means a local copy (developer setup); treat it as installed and do not
replace it unless the user asks.

## Step 2 - Install

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<skill>/scripts/relay-setup.ps1" -ProjectPath "<project>" -Install
```

The script adds `com.mypaxa00.manus-unity-relay` with the Git URL

```text
https://github.com/mypaxa00/manus-unity-relay.git?path=/packages/com.mypaxa00.manus-unity-relay#v1.0.2
```

If the relay is reachable it adds the package through the running Editor
(`unity command package add`), so no manifest edit is needed. Otherwise it edits
`Packages/manifest.json` directly: it backs the file up first, writes BOM-free UTF-8 (a
BOM makes Unity reject the manifest), and restores the backup if the result is not valid
JSON. Pass `-PackageRef main` to track the branch instead of the tag.

After installing, Unity only resolves the package when the Editor gets focus or reloads.
If no Editor is open, tell the user to open the project once. Auto-start is on by default,
so the relay starts with the Editor; if it does not, use Step 3.

## Step 3 - Ask the user to start the relay

Never start, restart or kill the relay yourself - it must run in the user's interactive
session, and the sandbox cannot reach that session. Ask the user to either

- use **Tools > Manus Unity CLI Relay > Start Manus Unity CLI Relay** in the Editor, or
- run `<project>\.manus-relay\Start-Relay.cmd`.

If the heartbeat is fresh but requests time out, ask for **Restart Manus Unity CLI Relay**
instead. Re-run Step 1 afterwards; continue only on `action: ready`.

Do not work around a missing relay by calling `unity.exe` directly from the sandbox: it has
no access to licensing, installed Editors or the running Editor.

## Removing the package

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<skill>/scripts/relay-setup.ps1" -ProjectPath "<project>" -Uninstall
```

Stop the relay first, then delete `.manus-relay` if the user wants the folder gone too.

## Reference

Read `references/package-reference.md` for the menu list, automation entry points, the
provisioning rules and troubleshooting.