# Installing the Manus Unity CLI Relay

## 1. Add the package

Open `Packages/manifest.json` in your project and add one line inside `"dependencies"`:

```json
"com.mypaxa00.manus-unity-relay": "https://github.com/mypaxa00/manus-unity-relay.git?path=/packages/com.mypaxa00.manus-unity-relay#v1.0.2"
```

Equivalent through the UI: **Window > Package Manager > + > Add package from git URL...**

Notes:

- The `?path=` part is required: the package lives in a subfolder of the repository.
- `#v1.0.2` is a Git tag. Pin it for stable installs, or use `#main` to track the latest commit.
- Private repository? Add the URL with credentials or configure a Git credential helper for
  your account; Unity uses your system Git.
- Offline or air-gapped? Clone the repository next to the project and use
  `"file:../manus-unity-relay/packages/com.mypaxa00.manus-unity-relay"` instead.

## 2. Let Unity import it

Switch to the Unity Editor. Unity resolves the package, compiles
`Manus.UnityRelay.Editor` and runs the provisioning code on the next domain reload.

If the Editor was already open, give it focus once, or run
**Window > Package Manager** and press **Refresh**.

## 3. Check that it worked

`Tools > Manus Unity CLI Relay` should now contain:

```text
Start Manus Unity CLI Relay
Start Manus Unity CLI Relay (Console Window)
Stop Manus Unity CLI Relay
Restart Manus Unity CLI Relay
Relay Status...
Open Relay Folder
Open Relay Log
Copy Agent Command
Re-create Relay Files
Auto-start With Editor        (checkmark)
```

The folder `<project>/.manus-relay` now contains `UnityRelay.ps1`, `urc.ps1`, `urc.cmd`,
`Start-Relay.cmd`, `Stop-Relay.cmd`, `relay.config.json`, `README.md` and the
`queue\ responses\ logs\ state\ archive\` directories.

## 4. Start it

Pick **Tools > Manus Unity CLI Relay > Start Manus Unity CLI Relay**. The relay starts hidden
in your session and begins writing `state\relay.status.json` (heartbeat, pid, user, session).

If auto-start is on (default), it also starts by itself whenever the Editor loads.

## 5. Verify from a terminal

```powershell
cd <project>\.manus-relay
.\urc.cmd status                 # relay info as JSON
.\urc.cmd unity --version        # runs the Unity CLI in your session
.\urc.cmd unity editors          # lists installed editors
.\urc.cmd unity licenses         # lists active licences
```

`exit=0` and sensible output mean the relay is working.

## Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| `Relay is not running (stale heartbeat)` | Relay stopped, crashed, or the machine slept | Start it from the Tools menu or `Start-Relay.cmd` |
| `Could not set integrity level ... Access is denied` in `logs\relay.log` | Harmless: the folders are already accessible | Ignore |
| `unity status` exits 12 | No Editor is open for that project | Open the project, or use `unity run` |
| `unity run` says another instance has the project open | `run` spawns a new batch Editor | Use `unity command ...` against the open Editor |
| Package not listed in Package Manager | Manifest syntax error or bad URL | Compare with the snippet above; `package.json` must exist at the `?path=` location |
| Menus missing | Compile errors after import | Check the Console; reimport the package |

## Uninstall

Remove the manifest line, then delete `<project>/.manus-relay` after stopping the relay.
The relay process itself exits within a second of the stop request.
