using System;
using System.IO;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// The save file: JSON in the app's own folder. Written to a temp file first and swapped in with File.Replace, which
    /// keeps the previous save as a backup; if the main file is ever missing or unreadable, the backup is loaded.
    /// </summary>
    public static class SaveSystem
    {
        static string Path { get { return System.IO.Path.Combine(Application.persistentDataPath, "ironclad_save.json"); } }
        static string Backup { get { return Path + ".bak"; } }
        static string Temp { get { return Path + ".tmp"; } }

        public static double Now { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0; } }

        public static GameState Load()
        {
            var s = Read(Path);
            if (s == null && File.Exists(Backup)) { s = Read(Backup); if (s != null) Debug.LogWarning("[Ironclad] save restored from its backup"); }
            return s;
        }

        static GameState Read(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var s = JsonUtility.FromJson<GameState>(File.ReadAllText(file));
                if (s != null) s.Repair();
                return s;
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] save unreadable (" + System.IO.Path.GetFileName(file) + "): " + e.Message); return null; }
        }

        public static void Save(GameState s)
        {
            try
            {
                s.savedAt = Now;
                File.WriteAllText(Temp, JsonUtility.ToJson(s));
                if (!File.Exists(Path)) { File.Move(Temp, Path); return; }
                try { File.Replace(Temp, Path, Backup); }
                catch (Exception)
                {
                    // No atomic replace here: keep the old save as the backup before the new one takes its place, so
                    // there is never a moment with no save on disk.
                    File.Copy(Path, Backup, true);
                    File.Copy(Temp, Path, true);
                    File.Delete(Temp);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] save failed: " + e.Message); }
        }

        /// <summary>Removes the save, its backup and any half-written temp file (delete account).</summary>
        public static void Delete()
        {
            foreach (var f in new[] { Path, Backup, Temp }) { try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { } }
        }
    }
}
