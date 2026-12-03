using System;
using System.IO;
using System.Linq;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class SaveDiagnostics
    {
        public const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/SaveDiagnosis";
        static SaveDiagnostics() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("SaveDiagnostics.request"))
                return;
            string command = File.ReadAllText("SaveDiagnostics.request").Trim();
            File.Delete("SaveDiagnostics.request");
            if (command == "status") Report();
            if (command == "verify") VerifyCompatibility();
        }

        public static void Report()
        {
            Directory.CreateDirectory(Output);
            var save = UnityEngine.Object.FindAnyObjectByType<SaveManager>(FindObjectsInactive.Include);
            var stage = UnityEngine.Object.FindAnyObjectByType<StageManager>(FindObjectsInactive.Include);
            string text = "Playing=" + EditorApplication.isPlaying + "\nPersistentPath=" + Application.persistentDataPath
                + "\nResearchTest=" + SessionState.GetBool(ResearchTools.TestKey, false)
                + "\nSaveTest=" + SessionState.GetBool(SaveTools.TestKey, false)
                + "\nOfflineTest=" + SessionState.GetBool(OfflineTools.TestKey, false)
                + "\nResearchPhase=" + SessionState.GetInt(ResearchTools.PhaseKey, 0)
                + "\nSavePhase=" + SessionState.GetInt(SaveTools.PhaseKey, 0)
                + "\nOfflinePhase=" + SessionState.GetInt(OfflineTools.PhaseKey, 0)
                + "\nGrowthPhase=" + SessionState.GetInt(ProgressionTools.PhaseKey, 0)
                + "\nTimeScale=" + Time.timeScale
                + "\nSaveFound=" + (bool)save + "\nSaveInstance=" + (bool)SaveManager.Instance;
            if (save)
                text += "\nEnabled=" + save.enabled + "\nActive=" + save.gameObject.activeInHierarchy
                    + "\nReady=" + save.IsReady + "\nRestoring=" + save.IsRestoring + "\nBlocked=" + save.SavingBlocked
                    + "\nLoaded=" + save.LoadedExisting + "\nStatus=" + save.Status + "\nError=" + save.LastError
                    + "\nSavePath=" + save.SavePath;
            if (stage)
                text += "\nPlanet=" + stage.CurrentPlanet + "\nLevel=" + stage.StageLevel + "\nPoints=" + stage.StagePoints
                    + "\nStageError=" + stage.LastError + "\nStageReady=" + stage.Ready;
            if (save && File.Exists(save.SavePath))
            {
                var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(save.SavePath));
                var data = JsonUtility.FromJson<SaveManager.Progress>(envelope.payload);
                text += "\nDiskVersion=" + data.version + "\nDiskOfflineNull=" + (data.offline == null)
                    + "\nDiskOffline=" + JsonUtility.ToJson(data.offline)
                    + "\nDiskOfflineValid=" + (data.offline != null && data.offline.IsValid());
            }
            File.WriteAllText(Output + "/status.txt", text);
        }
        private static void VerifyCompatibility()
        {
            Directory.CreateDirectory(Output);
            var checks = new System.Collections.Generic.List<string>();
            var save = UnityEngine.Object.FindAnyObjectByType<SaveManager>();
            var method = typeof(SaveManager).GetMethod("TryRead", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            SaveManager.Progress Read(string path)
            {
                object[] arguments = { path, null };
                if (!(bool)method.Invoke(save, arguments))
                    throw new Exception("Could not read fixture: " + path);
                return (SaveManager.Progress)arguments[1];
            }
            string Write(SaveManager.Progress data, string name)
            {
                string payload = JsonUtility.ToJson(data);
                var envelope = new Envelope { version = 1, payload = payload };
                using (var algorithm = System.Security.Cryptography.SHA256.Create())
                    envelope.checksum = Convert.ToBase64String(algorithm.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
                string path = Output + "/" + name + ".json";
                File.WriteAllText(path, JsonUtility.ToJson(envelope));
                return path;
            }
            void Check(bool value, string message)
            {
                if (!value) throw new Exception(message);
                checks.Add(message);
            }
            try
            {
                var data = Read(Output + "/Before/SpartaPlanet.Progress.v1.json");
                Check(data.version == 2 && !data.hasOfflineSnapshot && data.offline == null, "Actual pre-offline v2 save loads without a fictitious offline snapshot");
                var settings = AssetDatabase.LoadAssetAtPath<OfflineProgressSettings>("Assets/Settings/OfflineProgress.asset");
                var copied = JsonUtility.FromJson<SaveManager.Progress>(JsonUtility.ToJson(data));
                var result = OfflineProgressCalculator.Calculate(copied, DateTime.UtcNow, settings);
                Check(result.reason == OfflineStopReason.LegacySave && result.minerals == 0 && result.researchSpecimens == 0, "JsonUtility round-trip does not invent historical offline rewards");
                copied.version = 4;
                var migrated = Read(Write(copied, "migrated-v4"));
                Check(!migrated.hasOfflineSnapshot && migrated.stage == data.stage && migrated.seed == data.seed && migrated.inventory == data.inventory && migrated.research == data.research,
                    "A committed v4 checkpoint without an offline snapshot is readable and preserves player progress");
                data.version = 1;
                Check(!Read(Write(data, "legacy-v1")).hasOfflineSnapshot, "Legacy v1 save remains compatible");
                data.version = 3;
                data.offline = new OfflineSnapshot { combatPower = 100, mineralsPerSecond = 2, stages = new StageGrowthRules() };
                Check(Read(Write(data, "legacy-v3")).hasOfflineSnapshot, "Existing v3 offline snapshots migrate using explicit format detection");
                data.version = 4;
                data.hasOfflineSnapshot = true;
                data.offline.combatPower = -1;
                object[] invalid = { Write(data, "invalid-v4"), null };
                Check(!(bool)method.Invoke(save, invalid), "Malformed snapshots marked as present are still rejected");
                File.WriteAllText(Output + "/compatibility.json", JsonUtility.ToJson(new Verification { passed = true, checks = checks.ToArray() }, true));
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/compatibility.json", JsonUtility.ToJson(new Verification { passed = false, error = error.ToString(), checks = checks.ToArray() }, true));
            }
        }
        [Serializable] private sealed class Verification { public bool passed; public string error; public string[] checks; }
        [Serializable] private sealed class Envelope { public int version; public string checksum, payload; }
    }
}
