using System;
using System.IO;
using UnityEngine;

namespace TradeWinds
{
    // The crew's money, upgrades and market between launches. Lives on the host's computer.
    public static class CampaignStore
    {
        private static string FilePath { get { return Path.Combine(Application.persistentDataPath, "campaign.json"); } }
        // Automated checks must never touch the player's progress.
        private static bool Disabled { get { return Array.IndexOf(Environment.GetCommandLineArgs(), "--voyage-smoke") >= 0; } }

        public static bool TryLoad(out CampaignSave save)
        {
            save = default(CampaignSave);
            if (Disabled) return false;
            return TryRead(FilePath, out save) || TryRead(FilePath + ".bak", out save);
        }

        private static bool TryRead(string path, out CampaignSave save)
        {
            save = default(CampaignSave);
            try
            {
                if (!File.Exists(path)) return false;
                save = JsonUtility.FromJson<CampaignSave>(File.ReadAllText(path));
                new TradeVoyage().RestoreCampaign(save); // Throws when the file is damaged or from another version.
                return true;
            }
            catch (Exception error) { Debug.LogWarning("Campaign file ignored: " + path + ": " + error.Message); return false; }
        }

        public static void Write(CampaignSave save)
        {
            if (Disabled) return;
            try
            {
                string path = FilePath, temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(save));
                // The previous file becomes the backup, but a damaged one must not replace a good backup.
                CampaignSave previous;
                if (TryRead(path, out previous)) File.Replace(temporary, path, path + ".bak");
                else { File.Delete(path); File.Move(temporary, path); }
            }
            catch (Exception error) { Debug.LogWarning("Campaign was not saved: " + error.Message); }
        }
    }
}
