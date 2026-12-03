using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SpartaPlanet.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class OfflineTools
    {
        public const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/OfflineProgress";
        public const string PhaseKey = "SpartaPlanet.Offline.Phase";
        public const string TestKey = "SpartaPlanet.Offline.Test";
        static OfflineTools()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(PhaseKey, 0) > 0)
                    OfflineVerification.Begin();
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(PhaseKey, 0) > 0)
                    EditorApplication.delayCall += () =>
                    {
                        if (SessionState.GetInt(PhaseKey, 0) == 2)
                            BackdateFixture();
                        if (SessionState.GetInt(PhaseKey, 0) == 3)
                            File.WriteAllText(Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.Verification.json"), "damaged primary test fixture");
                        SessionState.SetBool(ResearchTools.TestKey, true);
                        SessionState.SetBool(SaveTools.TestKey, true);
                        SessionState.SetBool(TestKey, true);
                        EditorApplication.isPlaying = true;
                    };
            };
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Offline.request"))
                return;
            string command = File.ReadAllText("Offline.request").Trim();
            File.Delete("Offline.request");
            try
            {
                if (command == "setup") Setup();
                if (command == "verify") Verify();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/error.txt", error.ToString());
                Debug.LogException(error);
            }
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Ref(UnityEngine.Object owner, string field, UnityEngine.Object value) => SupplyTools.Ref(owner, field, value);

        [MenuItem("Tools/SpartaPlanet/Set Up Offline Progress")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode first.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity" || Find<OfflineProgressManager>())
                throw new InvalidOperationException("Open SampleScene; do not reinstall an existing offline manager.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-LiveScene.unity", true);
            var settings = ScriptableObject.CreateInstance<OfflineProgressSettings>();
            AssetDatabase.CreateAsset(settings, "Assets/Settings/OfflineProgress.asset");
            var manager = new GameObject("OfflineProgressManager").AddComponent<OfflineProgressManager>();
            Ref(manager, "settings", settings);
            Ref(manager, "stages", Find<SpartaPlanet.World.StageManager>());
            Ref(manager, "station", Find<DefenseBase>());
            Ref(manager, "starterTurret", Find<DefenseBase>().GetComponentInChildren<BaseTurret>());
            Ref(manager, "inventory", Find<TurretInventoryManager>());
            Ref(manager, "collector", Find<SpartaPlanet.Economy.ResourceCollector>());
            Ref(Find<SaveManager>(), "offline", manager);
            foreach (string name in new[] { "Basic", "Explosive", "Chain", "Slow" })
            {
                string path = "Assets/Prefabs/Turret/Turret_" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!root.GetComponent<CCombatPower>())
                        root.AddComponent<CCombatPower>();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var starter = Find<DefenseBase>().GetComponentInChildren<BaseTurret>();
            if (!starter.GetComponent<CCombatPower>())
                starter.gameObject.AddComponent<CCombatPower>();

            var rootUI = new GameObject("OfflineCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = rootUI.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            var scaler = rootUI.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var hud = rootUI.AddComponent<OfflineProgressHUD>();
            Ref(hud, "manager", manager);
            var badge = ResearchTools.Rect("PowerPanel", rootUI.transform, 20, 296, 280, 66);
            badge.gameObject.AddComponent<Image>().color = new Color(.025f, .045f, .075f, .9f);
            Ref(hud, "power", ResearchTools.Label("Power", badge, 12, 8, 260, 52, "COMBAT POWER\nOffline efficiency", 14));

            var overlay = ResearchTools.Rect("OfflineResult", rootUI.transform, 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .75f);
            var panel = ResearchTools.Rect("Panel", overlay, 0, 0, 540, 410);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            panel.gameObject.AddComponent<Image>().color = new Color(.035f, .065f, .10f);
            ResearchTools.Label("Title", panel, 24, 18, 490, 36, "OFFLINE PROGRESS", 24);
            Ref(hud, "summary", ResearchTools.Label("Summary", panel, 24, 70, 490, 265,
                "Away: 1h 0m\nCombat power: 100\nSTAGE 1 -> 8\nMinerals +500\n연구표본 +100\n\nRewards saved automatically.", 17));
            Ref(hud, "close", ResearchTools.Button("Continue", panel, 24, 354, 492, 36, "CONTINUE"));
            Ref(hud, "panel", overlay.gameObject);
            overlay.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/setup.txt", "Offline manager, settings, combat power components and scene-authored receipt UI installed.");
        }

        [MenuItem("Tools/SpartaPlanet/Verify Offline Progress")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!Find<OfflineProgressManager>())
                throw new InvalidOperationException("Install offline progress first.");
            string path = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.Verification.json");
            foreach (string suffix in new[] { "", ".bak", ".tmp", ".reset" })
                if (File.Exists(path + suffix)) File.Delete(path + suffix);
            PlayerPrefs.DeleteKey("SpartaPlanet.Turrets.v1.Verification");
            PlayerPrefs.DeleteKey("SpartaPlanet.Research.v1.Verification");
            SessionState.SetInt("SpartaPlanet.GameplayPolish.Phase", 0);
            SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", false);
            SessionState.SetInt(ProgressionTools.PhaseKey, 0);
            SessionState.SetInt(ResearchTools.PhaseKey, 0);
            SessionState.SetInt(SaveTools.PhaseKey, 0);
            SessionState.SetBool(ResearchTools.TestKey, true);
            SessionState.SetBool(SaveTools.TestKey, true);
            SessionState.SetBool(TestKey, true);
            SessionState.SetInt(PhaseKey, 1);
            SessionState.SetString("SpartaPlanet.Offline.Checks", "");
            EditorApplication.isPlaying = true;
        }

        private static void BackdateFixture()
        {
            string path = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.Verification.json");
            var envelope = JsonUtility.FromJson<TestEnvelope>(File.ReadAllText(path));
            var progress = JsonUtility.FromJson<SaveManager.Progress>(envelope.payload);
            progress.savedUtc = DateTime.UtcNow.AddHours(-1).ToString("O");
            envelope.payload = JsonUtility.ToJson(progress);
            using (var hash = SHA256.Create())
                envelope.checksum = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(envelope.payload)));
            File.WriteAllText(path, JsonUtility.ToJson(envelope));
            File.Copy(path, path + ".bak", true);
            File.WriteAllText(Output + "/fixture.json", envelope.payload);
        }

        [Serializable] private sealed class TestEnvelope { public int version = 1; public string checksum, payload; }
    }
}
