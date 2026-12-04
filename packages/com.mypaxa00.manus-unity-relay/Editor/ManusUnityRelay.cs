using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Manus.UnityRelay.Editor
{
    /// <summary>
    /// Provisions the Manus Unity Relay inside the project and exposes it in the
    /// Tools menu. The relay is a PowerShell service running in the logged-in
    /// user's session; a sandboxed agent writes requests into .manus-relay\queue
    /// and reads answers from .manus-relay\responses.
    /// </summary>
    [InitializeOnLoad]
    public static class ManusUnityRelay
    {
        public const string PackageName = "com.mypaxa00.manus-unity-relay";
        public const string MenuRoot = "Tools/Manus Unity CLI Relay/";

        static string cachedVersion;

        /// <summary>
        /// Version taken from the package's package.json so that a version bump always
        /// triggers re-provisioning, without editing this file.
        /// </summary>
        public static string PackageVersion
        {
            get
            {
                if (cachedVersion != null) return cachedVersion;
                string version = null;
                try
                {
                    // Disk first: during the very first import the package's assets are
                    // not yet in the AssetDatabase, but the files are already on disk.
                    string manifestPath = Path.GetFullPath(Path.Combine("Packages", PackageName, "package.json"));
                    if (File.Exists(manifestPath))
                    {
                        Match fileMatch = Regex.Match(File.ReadAllText(manifestPath), "\"version\"\\s*:\\s*\"([^\"]+)\"");
                        if (fileMatch.Success) version = fileMatch.Groups[1].Value;
                    }

                    if (version == null)
                    {
                        TextAsset manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(
                            "Packages/" + PackageName + "/package.json");
                        if (manifest != null)
                        {
                            Match match = Regex.Match(manifest.text, "\"version\"\\s*:\\s*\"([^\"]+)\"");
                            if (match.Success) version = match.Groups[1].Value;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Manus Unity CLI Relay] Could not read the package version: " + e.Message);
                }
                // Only cache a real version, so a failed first read is retried on the next reload.
                if (version != null) cachedVersion = version;
                return version ?? "0.0.0";
            }
        }

        const string PrefAutoStart = "ManusUnityRelay.AutoStart";
        const string PrefRoot = "ManusUnityRelay.Root";
        const string MarkerFile = "provision.json";
        const string HeartbeatRelative = @"state\relay.status.json";
        const string StopRelative = @"state\relay.stop";

        static readonly string[] Folders = { "", "queue", "responses", "logs", "state", "archive" };

        // Provisioned file name -> template file name inside Editor/Templates.
        static readonly Dictionary<string, string> ProvisionedFiles = new Dictionary<string, string>
        {
            { "UnityRelay.ps1", "UnityRelay.ps1.txt" },
            { "urc.ps1", "urc.ps1.txt" },
            { "urc.cmd", "urc.cmd.txt" },
            { "Start-Relay.cmd", "Start-Relay.cmd.txt" },
            { "Stop-Relay.cmd", "Stop-Relay.cmd.txt" },
            { "README.md", "RelayReadme.md.txt" },
        };

        static ManusUnityRelay()
        {
            // Runs on every domain reload, including batch-mode imports, so the
            // relay folder exists as soon as the package is resolved.
            try
            {
                EnsureProvisioned(false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Manus Unity CLI Relay] Could not provision relay files: " + e.Message);
                return;
            }

            if (!Application.isBatchMode)
            {
                EditorApplication.delayCall += AutoStartIfEnabled;
            }
        }

        // ------------------------------------------------------------ paths --

        public static string ProjectRoot
        {
            get
            {
                DirectoryInfo assets = new DirectoryInfo(Application.dataPath);
                return assets.Parent != null ? assets.Parent.FullName : Application.dataPath;
            }
        }

        public static string RelayRoot
        {
            get
            {
                string fromEnv = Environment.GetEnvironmentVariable("UNITY_RELAY_ROOT");
                if (!string.IsNullOrEmpty(fromEnv)) return fromEnv;

                string fromPref = EditorPrefs.GetString(PrefRoot, string.Empty);
                if (!string.IsNullOrEmpty(fromPref)) return fromPref;

                return Path.Combine(ProjectRoot, ".manus-relay");
            }
        }

        public static string HeartbeatPath { get { return Path.Combine(RelayRoot, HeartbeatRelative); } }

        // ---------------------------------------------------- provisioning --

        public static void EnsureProvisioned(bool force)
        {
            string root = RelayRoot;
            foreach (string folder in Folders)
            {
                string path = string.IsNullOrEmpty(folder) ? root : Path.Combine(root, folder);
                Directory.CreateDirectory(path);
            }

            string marker = Path.Combine(root, MarkerFile);
            string markerText = File.Exists(marker) ? File.ReadAllText(marker) : string.Empty;
            bool sameVersion = markerText.Contains("\"version\": \"" + PackageVersion + "\"");

            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            foreach (KeyValuePair<string, string> entry in ProvisionedFiles)
            {
                string destination = Path.Combine(root, entry.Key);
                if (force || !sameVersion || !File.Exists(destination))
                {
                    File.WriteAllText(destination, ReadTemplate(entry.Value), utf8NoBom);
                }
            }

            string config = Path.Combine(root, "relay.config.json");
            if (force || !File.Exists(config))
            {
                File.WriteAllText(config, BuildConfigJson(), utf8NoBom);
            }

            File.WriteAllText(
                marker,
                "{\n  \"version\": \"" + PackageVersion + "\",\n  \"provisionedAt\": \"" +
                DateTime.Now.ToString("o") + "\"\n}\n",
                utf8NoBom);
        }

        static string ReadTemplate(string templateName)
        {
            // Embedded package first (fast, no AssetDatabase), then the usual
            // local/registry locations through the AssetDatabase.
            string embedded = Path.Combine(ProjectRoot, "Packages", PackageName, "Editor", "Templates", templateName);
            if (File.Exists(embedded)) return File.ReadAllText(embedded, Encoding.UTF8);

            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Packages/" + PackageName + "/Editor/Templates/" + templateName);
            if (asset != null) return asset.text;

            throw new FileNotFoundException("Relay template not found: " + templateName, embedded);
        }

        static string BuildConfigJson()
        {
            string cli = FindUnityCli();
            string editor = EditorApplication.applicationPath;
            string editorVersionFolder = string.Empty;
            string licensing = string.Empty;
            if (!string.IsNullOrEmpty(editor))
            {
                DirectoryInfo editorFolder = new DirectoryInfo(Path.GetDirectoryName(editor));
                if (editorFolder != null && editorFolder.Parent != null)
                {
                    editorVersionFolder = editorFolder.Parent.FullName;
                    licensing = Path.GetFullPath(Path.Combine(editor, @"..\Data\Resources\Licensing\Client\Unity.Licensing.Client.exe"));
                }
            }

            bool hasLicensing = licensing.Length > 0 && File.Exists(licensing);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"pollMs\": 250,");
            sb.AppendLine("  \"defaultTimeoutSec\": 300,");
            sb.AppendLine("  \"maxResponseChars\": 400000,");
            sb.AppendLine("  \"allowElevated\": true,");
            sb.AppendLine();
            sb.AppendLine("  \"aliases\": {");
            sb.AppendLine("    \"unity\": \"" + JsonEscape(cli) + "\",");
            sb.AppendLine("    \"editor\": \"" + JsonEscape(editor) + "\"" + (hasLicensing ? "," : string.Empty));
            if (hasLicensing)
            {
                sb.AppendLine("    \"licensing\": \"" + JsonEscape(licensing) + "\"");
            }
            sb.AppendLine("  },");
            sb.AppendLine();
            sb.AppendLine("  \"allowRawPaths\": [");

            List<string> patterns = new List<string>();
            if (editorVersionFolder.Length > 0) patterns.Add(editorVersionFolder + "\\*");
            if (!string.IsNullOrEmpty(cli))
            {
                string cliFolder = Path.GetDirectoryName(cli);
                if (!string.IsNullOrEmpty(cliFolder)) patterns.Add(cliFolder + "\\*.exe");
            }
            patterns.Add("C:\\Program Files\\Unity*\\*");

            for (int i = 0; i < patterns.Count; i++)
            {
                sb.AppendLine("    \"" + JsonEscape(patterns[i]) + "\"" + (i < patterns.Count - 1 ? "," : string.Empty));
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        static string FindUnityCli()
        {
            string local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Unity\bin\unity.exe");
            if (File.Exists(local)) return local;

            string pathVariable = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string part in pathVariable.Split(';'))
            {
                if (string.IsNullOrEmpty(part)) continue;
                try
                {
                    string candidate = Path.Combine(part.Trim('"'), "unity.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException)
                {
                    // Malformed PATH entry - ignore.
                }
            }
            return string.Empty;
        }

        static string JsonEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        // ------------------------------------------------------ relay state --

        public static bool IsRelayRunning()
        {
            string heartbeat = HeartbeatPath;
            if (!File.Exists(heartbeat)) return false;
            double age = (DateTime.UtcNow - File.GetLastWriteTimeUtc(heartbeat)).TotalSeconds;
            return age < 15.0;
        }

        public static string ReadHeartbeat()
        {
            try
            {
                return File.Exists(HeartbeatPath) ? File.ReadAllText(HeartbeatPath) : string.Empty;
            }
            catch (IOException)
            {
                return string.Empty;
            }
        }

        static string FieldFromHeartbeat(string json, string field)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            Match match = Regex.Match(json, "\"" + field + "\"\\s*:\\s*\"?([^,\"}]+)\"?");
            return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
        }

        // -------------------------------------------------------- controls --

        public static void StartRelay(bool visible)
        {
            try
            {
                EnsureProvisioned(false);
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Manus Unity CLI Relay", "Could not provision relay files:\n" + e.Message, "OK");
                return;
            }

            if (IsRelayRunning())
            {
                Debug.Log("[Manus Unity CLI Relay] Relay is already running.");
                if (visible) ShowStatusDialog();
                return;
            }

            string script = Path.Combine(RelayRoot, "UnityRelay.ps1");
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"",
                WorkingDirectory = RelayRoot,
            };

            if (visible)
            {
                startInfo.UseShellExecute = true;
                startInfo.WindowStyle = ProcessWindowStyle.Normal;
            }
            else
            {
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
            }

            try
            {
                Process.Start(startInfo);
            }
            catch (Exception e)
            {
                Debug.LogError("[Manus Unity CLI Relay] Could not start the relay: " + e.Message);
                EditorUtility.DisplayDialog("Manus Unity CLI Relay", "Could not start the relay:\n" + e.Message, "OK");
                return;
            }

            // Give it a moment so the log reports the real state.
            DateTime deadline = DateTime.UtcNow.AddSeconds(8);
            while (DateTime.UtcNow < deadline && !IsRelayRunning())
            {
                System.Threading.Thread.Sleep(200);
            }

            if (IsRelayRunning())
            {
                Debug.Log("[Manus Unity CLI Relay] Started (pid " + FieldFromHeartbeat(ReadHeartbeat(), "pid") + ").");
            }
            else
            {
                Debug.LogWarning("[Manus Unity CLI Relay] Started, but no heartbeat yet. See " +
                                 Path.Combine(RelayRoot, @"logs\relay.log") + ".");
            }
        }

        public static void StopRelay()
        {
            if (!IsRelayRunning())
            {
                Debug.Log("[Manus Unity CLI Relay] Relay is not running.");
                return;
            }

            string stopFile = Path.Combine(RelayRoot, StopRelative);
            Directory.CreateDirectory(Path.GetDirectoryName(stopFile));
            File.WriteAllText(stopFile, "stop from Unity menu " + DateTime.Now.ToString("o"));

            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < deadline && IsRelayRunning())
            {
                System.Threading.Thread.Sleep(200);
            }

            if (IsRelayRunning())
            {
                Debug.LogWarning("[Manus Unity CLI Relay] The relay did not stop in time.");
            }
            else
            {
                Debug.Log("[Manus Unity CLI Relay] Relay stopped.");
            }
        }

        public static void ShowStatusDialog()
        {
            string json = ReadHeartbeat();
            string body;
            if (IsRelayRunning())
            {
                body = "State:   running\n" +
                       "PID:     " + FieldFromHeartbeat(json, "pid") + "\n" +
                       "User:    " + FieldFromHeartbeat(json, "user") + "\n" +
                       "Session: " + FieldFromHeartbeat(json, "sessionId") + "\n" +
                       "Root:    " + RelayRoot;
            }
            else
            {
                body = "State:   not running\nRoot:    " + RelayRoot +
                       "\n\nStart it with Tools > Manus Unity CLI Relay > Start Manus Unity CLI Relay.";
            }
            EditorUtility.DisplayDialog("Manus Unity CLI Relay", body, "OK");
        }

        static void AutoStartIfEnabled()
        {
            if (!EditorPrefs.GetBool(PrefAutoStart, true)) return;
            if (IsRelayRunning()) return;
            Debug.Log("[Manus Unity CLI Relay] Auto-starting the relay for this project.");
            StartRelay(false);
        }

        // ----------------------------------------------------------- menus --

        [MenuItem(MenuRoot + "Start Manus Unity CLI Relay", false, 1)]
        public static void MenuStart()
        {
            StartRelay(false);
        }

        [MenuItem(MenuRoot + "Start Manus Unity CLI Relay (Console Window)", false, 2)]
        public static void MenuStartVisible()
        {
            StartRelay(true);
        }

        [MenuItem(MenuRoot + "Stop Manus Unity CLI Relay", false, 3)]
        public static void MenuStop()
        {
            StopRelay();
        }

        [MenuItem(MenuRoot + "Restart Manus Unity CLI Relay", false, 4)]
        public static void MenuRestart()
        {
            StopRelay();
            StartRelay(false);
        }

        [MenuItem(MenuRoot + "Relay Status...", false, 20)]
        public static void MenuStatus()
        {
            ShowStatusDialog();
        }

        [MenuItem(MenuRoot + "Open Relay Folder", false, 21)]
        public static void MenuOpenFolder()
        {
            EnsureProvisioned(false);
            EditorUtility.RevealInFinder(RelayRoot);
        }

        [MenuItem(MenuRoot + "Open Relay Log", false, 22)]
        public static void MenuOpenLog()
        {
            string log = Path.Combine(RelayRoot, @"logs\relay.log");
            if (File.Exists(log)) EditorUtility.OpenWithDefaultApp(log);
            else Debug.Log("[Manus Unity CLI Relay] No relay log yet: " + log);
        }

        [MenuItem(MenuRoot + "Copy Agent Command", false, 23)]
        public static void MenuCopyAgentCommand()
        {
            string wrapper = @"C:\Users\" + Environment.UserName +
                             @"\.manus\user-skills\unity-relay\scripts\unity-relay.ps1";
            string command = "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + wrapper +
                             "\" -RelayRoot \"" + RelayRoot + "\" status";
            EditorGUIUtility.systemCopyBuffer = command;
            Debug.Log("[Manus Unity CLI Relay] Copied: " + command);
        }

        [MenuItem(MenuRoot + "Re-create Relay Files", false, 40)]
        public static void MenuReprovision()
        {
            try
            {
                EnsureProvisioned(true);
                Debug.Log("[Manus Unity CLI Relay] Relay files re-created in " + RelayRoot);
            }
            catch (Exception e)
            {
                Debug.LogError("[Manus Unity CLI Relay] Re-provisioning failed: " + e.Message);
            }
        }

        [MenuItem(MenuRoot + "Auto-start With Editor", false, 41)]
        public static void MenuToggleAutoStart()
        {
            bool value = !EditorPrefs.GetBool(PrefAutoStart, true);
            EditorPrefs.SetBool(PrefAutoStart, value);
            Debug.Log("[Manus Unity CLI Relay] Auto-start " + (value ? "enabled" : "disabled") + ".");
        }

        [MenuItem(MenuRoot + "Auto-start With Editor", true)]
        public static bool MenuToggleAutoStartValidate()
        {
            Menu.SetChecked(MenuRoot + "Auto-start With Editor", EditorPrefs.GetBool(PrefAutoStart, true));
            return true;
        }

        // Automation entry points:
        //   unity run <project> -executeMethod Manus.UnityRelay.Editor.ManusUnityRelay.RelayStart -quit
        public static void RelayStart() { StartRelay(false); }
        public static void RelayStop() { StopRelay(); }
        public static void RelayProvision() { EnsureProvisioned(true); }
        public static void RelayStatus() { Debug.Log("[Manus Unity CLI Relay] running=" + IsRelayRunning() + " root=" + RelayRoot); }
    }
}
