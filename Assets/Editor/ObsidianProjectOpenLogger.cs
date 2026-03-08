using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ObsidianProjectOpenLogger
{
    private const string SessionKey = "ObsidianProjectOpenLogger.Recorded";
    private const string DefaultNotePath = "00_Inbox/Unity-Codex-Worklog.md";

    static ObsidianProjectOpenLogger()
    {
        if (SessionState.GetBool(SessionKey, false))
        {
            return;
        }

        SessionState.SetBool(SessionKey, true);
        EditorApplication.delayCall += TryWriteProjectOpenLog;
    }

    private static void TryWriteProjectOpenLog()
    {
        try
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot))
            {
                return;
            }

            string configPath = Path.Combine(projectRoot, "Tools", "Obsidian", "obsidian-log.config.ps1");
            if (!File.Exists(configPath))
            {
                Debug.Log("Obsidian auto log skipped: config file not found.");
                return;
            }

            string configText = File.ReadAllText(configPath);
            string vaultPath = ReadConfigValue(configText, "VaultPath");
            if (string.IsNullOrWhiteSpace(vaultPath))
            {
                Debug.LogWarning("Obsidian auto log skipped: VaultPath is missing.");
                return;
            }

            string notePath = ReadConfigValue(configText, "NotePath");
            if (string.IsNullOrWhiteSpace(notePath))
            {
                notePath = DefaultNotePath;
            }

            string noteAbsolutePath = Path.Combine(NormalizePath(vaultPath), NormalizePath(notePath));
            string noteDirectory = Path.GetDirectoryName(noteAbsolutePath);
            if (string.IsNullOrEmpty(noteDirectory))
            {
                return;
            }

            Directory.CreateDirectory(noteDirectory);

            if (!File.Exists(noteAbsolutePath))
            {
                File.WriteAllText(noteAbsolutePath, "# Unity Codex Worklog" + Environment.NewLine + Environment.NewLine, Encoding.UTF8);
            }

            DateTime now = DateTime.Now;
            string projectName = new DirectoryInfo(projectRoot).Name;
            string activeScene = EditorScenePathOrFallback();

            string entry =
                Environment.NewLine +
                "## " + now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
                "- event: unity-project-open" + Environment.NewLine +
                "- project: " + projectName + Environment.NewLine +
                "- path: " + projectRoot + Environment.NewLine +
                "- scene: " + activeScene + Environment.NewLine +
                "- unity-version: " + Application.unityVersion + Environment.NewLine +
                "- tags: #codex #unity #project-open #" + now.ToString("yyyyMMdd") + Environment.NewLine;

            File.AppendAllText(noteAbsolutePath, entry, Encoding.UTF8);
            Debug.Log("Obsidian auto log recorded: " + noteAbsolutePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Obsidian auto log failed: " + ex.Message);
        }
    }

    private static string ReadConfigValue(string configText, string key)
    {
        Match match = Regex.Match(
            configText,
            "\\$script:" + Regex.Escape(key) + "\\s*=\\s*\"([^\"]+)\"",
            RegexOptions.Multiline);

        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
    }

    private static string EditorScenePathOrFallback()
    {
        string scenePath = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
        return string.IsNullOrWhiteSpace(scenePath) ? "(unsaved scene)" : scenePath;
    }
}
