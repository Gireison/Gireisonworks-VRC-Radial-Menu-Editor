using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gireisonworks.MenuEditor
{
    /// <summary>
    /// Copies every menu / parameter asset to "&lt;project&gt;/Gireisonworks Backups/Menu Editor/&lt;timestamp&gt;/"
    /// before the tool changes it for the first time in an editor session. The folder lies outside "Assets",
    /// so Unity does not import the copies. Restoring copies the file back, so the GUID and all references stay intact.
    /// </summary>
    public static class GWBackup
    {
        const string EnabledKey = "Gireisonworks.MenuEditor.Backup";
        const string LegacyEnabledKey = "Gireisonworks.MenuAdjuster.Backup"; // name before the rename to Menu Editor
        const string StampFormat = "yyyy-MM-dd_HH-mm-ss";

        static string sessionDir;
        static readonly HashSet<string> done = new HashSet<string>();

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, EditorPrefs.GetBool(LegacyEnabledKey, true));
            set => EditorPrefs.SetBool(EnabledKey, value);
        }

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string Root => Path.Combine(ProjectRoot, "Gireisonworks Backups", "Menu Editor");
        /// <summary>Backup folder used before the tool was renamed from Menu Adjuster. Still listed, never written to.</summary>
        static string LegacyRoot => Path.Combine(ProjectRoot, "Gireisonworks Backups", "Menu Adjuster");

        public static void Ensure(Object asset)
        {
            if (!Enabled || asset == null) return;
            EnsurePath(AssetDatabase.GetAssetPath(asset));
        }

        static void EnsurePath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !done.Add(assetPath)) return;
            var src = Path.Combine(ProjectRoot, assetPath);
            if (!File.Exists(src)) return;
            if (sessionDir == null) sessionDir = Path.Combine(Root, DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture));
            var dst = Path.Combine(sessionDir, assetPath);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(src, dst, true);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Gireisonworks Menu Editor] Backup of {assetPath} failed: {e.Message}");
            }
        }

        public class BackupSet
        {
            public string dir;
            public string label;
            public List<string> files = new List<string>(); // asset paths relative to the project, "/" separated
        }

        public static List<BackupSet> List()
        {
            var result = new List<BackupSet>();
            var dirs = new[] { Root, LegacyRoot }.Where(Directory.Exists).SelectMany(Directory.GetDirectories)
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal);
            foreach (var dir in dirs)
            {
                var set = new BackupSet { dir = dir, label = Path.GetFileName(dir) };
                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    set.files.Add(f.Substring(dir.Length + 1).Replace('\\', '/'));
                set.files.Sort(StringComparer.Ordinal);
                if (set.files.Count > 0) result.Add(set);
            }
            return result;
        }

        /// <summary>Copies the backed-up files over the current assets (after backing up the current state).</summary>
        public static void Restore(BackupSet set)
        {
            // The current state goes into a new backup folder, so a restore can be undone as well.
            sessionDir = null;
            done.Clear();
            foreach (var f in set.files) EnsurePath(f);

            foreach (var f in set.files)
            {
                var dst = Path.Combine(ProjectRoot, f);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(Path.Combine(set.dir, f), dst, true);
                AssetDatabase.ImportAsset(f, ImportAssetOptions.ForceUpdate);
            }
            // Edits after the restore get a fresh backup of the restored state.
            sessionDir = null;
            done.Clear();
        }
    }
}
