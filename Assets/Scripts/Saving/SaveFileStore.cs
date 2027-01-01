using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MyGame.Saving
{
    /// <summary>
    /// Safe file IO for save files.
    ///
    /// WRITE:  data -> "file.tmp" (flushed to disk) -> read back + checksum verified -> File.Replace over the real file,
    ///         which also keeps the previous good file as "file.bak". A crash or power cut at ANY point leaves either the
    ///         old file or the new file intact, never a half-written one.
    /// READ:   file -> if missing/corrupt, file.bak -> if that fails, file.tmp. Every candidate must pass its checksum.
    /// </summary>
    public static class SaveFileStore
    {
        /// <summary>Bump when the SaveData layout changes in a way old code cannot read. Older files still load.</summary>
        public const int CurrentVersion = 1;

        [Serializable]
        sealed class Envelope
        {
            public int format;
            public string checksum;   // SHA-256 of payload
            public string payload;    // the SaveData as JSON
        }

        public static string Folder(SaveConfig cfg)
        {
            string f = string.IsNullOrWhiteSpace(cfg.folderName) ? "Saves" : cfg.folderName;
            return Path.Combine(Application.persistentDataPath, f);
        }

        /// <summary>Returns the save directory, creating it if necessary.</summary>
        public static string EnsureFolder(SaveConfig cfg)
        {
            string directory = Folder(cfg);
            Directory.CreateDirectory(directory);
            return directory;
        }

        public static string PathFor(SaveConfig cfg, int index)
        {
            string name = index <= 0 ? "autosave" : "slot_" + index.ToString("00");
            string ext = string.IsNullOrWhiteSpace(cfg.fileExtension) ? ".sav" : cfg.fileExtension;
            if (!ext.StartsWith(".")) ext = "." + ext;
            return Path.Combine(Folder(cfg), name + ext);
        }

        public static bool AnyFileExists(SaveConfig cfg, int index)
        {
            string p = PathFor(cfg, index);
            return File.Exists(p) || File.Exists(p + ".bak") || File.Exists(p + ".tmp");
        }

        // ------------------------------------------------------------------ write

        public static bool Write(SaveConfig cfg, int index, SaveData data)
        {
            string path = PathFor(cfg, index);
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            try
            {
                string payload = JsonUtility.ToJson(data);
                var env = new Envelope { format = CurrentVersion, checksum = Hash(payload), payload = payload };
                byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(env));

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);   // force it onto the disk, not just the OS cache
                }

                // Never replace a good file with something we cannot read back.
                if (!TryParse(File.ReadAllText(tmp, Encoding.UTF8), out _))
                    throw new IOException("The temporary save failed verification.");

                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, cfg.keepBackup ? bak : null); }
                    catch (Exception)
                    {
                        // Some platforms / file systems do not support Replace: copy manually, backup first.
                        if (cfg.keepBackup) File.Copy(path, bak, true);
                        File.Copy(tmp, path, true);
                        File.Delete(tmp);
                    }
                }
                else File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Could not write '{path}': {e.Message}");
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignore */ }
                return false;
            }
        }

        // ------------------------------------------------------------------ read

        public static bool TryRead(SaveConfig cfg, int index, out SaveData data, out bool recovered)
        {
            string path = PathFor(cfg, index);
            recovered = false;
            if (TryReadFile(path, out data)) return true;

            if (TryReadFile(path + ".bak", out data)) { recovered = true; Debug.LogWarning($"[Save] '{path}' was unreadable, recovered from its backup."); return true; }
            if (TryReadFile(path + ".tmp", out data)) { recovered = true; Debug.LogWarning($"[Save] '{path}' was unreadable, recovered from an unfinished write."); return true; }

            data = null;
            return false;
        }

        static bool TryReadFile(string path, out SaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                return TryParse(File.ReadAllText(path, Encoding.UTF8), out data);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not read '{path}': {e.Message}");
                return false;
            }
        }

        static bool TryParse(string json, out SaveData data)
        {
            data = null;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                var env = JsonUtility.FromJson<Envelope>(json);
                if (env == null || string.IsNullOrEmpty(env.payload)) return false;
                if (!string.Equals(env.checksum, Hash(env.payload), StringComparison.Ordinal)) return false;

                var parsed = JsonUtility.FromJson<SaveData>(env.payload);
                if (parsed == null || parsed.version > CurrentVersion) return false;   // made by a newer game version
                data = parsed;
                return true;
            }
            catch (Exception) { return false; }
        }

        static string Hash(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
