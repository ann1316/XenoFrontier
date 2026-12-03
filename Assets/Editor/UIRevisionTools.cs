using System;
using System.IO;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class UIRevisionTools
    {
        public const string Output = "Logs/UIRevision";
        private static UITheme theme;
        static UIRevisionTools() => EditorApplication.update += Poll;

        private static void Poll()
        {
            const string request = "UIRevision.request";
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request))
                return;
            try
            {
                string command = File.ReadAllText(request).Trim();
                File.Delete(request);
                if (command == "apply") Apply();
                if (command == "verify") UIRevisionVerification.Begin();
                if (command == "upgrade-labels") ApplyUpgradeLabels();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/error.txt", error.ToString());
                Debug.LogException(error);
            }
        }

        public static T Find<T>() where T : UnityEngine.Object => GameplayPolishTools.Find<T>();
        private static void ApplyUpgradeLabels()
        {
            var hud = Find<ResearchHUD>();
            if (!hud)
                throw new InvalidOperationException("Open the gameplay scene first.");
            var scene = hud.gameObject.scene;
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-UpgradeLabels-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            Get<Button>(hud, "runTab").GetComponentInChildren<Text>(true).text = "기지 강화";
            Get<Text>(hud, "message").text = "";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Output + "/upgrade-labels.txt", "PASS: 기지 강화 tab; footer text cleared.");
        }
        public static T Get<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object => GameplayPolishTools.Get<T>(owner, field);
        private static void Ref(UnityEngine.Object owner, string field, UnityEngine.Object value) => GameplayPolishTools.Ref(owner, field, value);
        private static void Delete(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var child = parent.Find(name);
            var rect = child ? (RectTransform)child : new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
        private static Text Text(string name, Transform parent, string text, Vector2 position, Vector2 size, int fontSize = 20)
        {
            var rect = Rect(name, parent, position, size);
            var label = rect.GetComponent<Text>() ?? rect.gameObject.AddComponent<Text>();
            label.font = theme.Font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = fontSize;
            return label;
        }
        private static Button Button(string name, Transform parent, string label, Vector2 position, Vector2 size)
        {
            var rect = Rect(name, parent, position, size);
            var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            image.sprite = theme.Frame(UIFrameKind.Amber);
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            image.pixelsPerUnitMultiplier = 3;
            var button = rect.GetComponent<Button>() ?? rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text("Label", rect, label, Vector2.zero, size - new Vector2(20, 8), 21);
            return button;
        }
        private static GameObject Modal(string name, Transform root, out RectTransform panel)
        {
            var overlay = Rect(name, root, Vector2.zero, Vector2.zero);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var image = overlay.GetComponent<Image>() ?? overlay.gameObject.AddComponent<Image>();
            image.color = new Color(0, 0, 0, 0.8f);
            image.raycastTarget = true;
            panel = Rect("Panel", overlay, Vector2.zero, new Vector2(620, 260));
            var background = panel.GetComponent<Image>() ?? panel.gameObject.AddComponent<Image>();
            background.sprite = theme.Frame(UIFrameKind.Panel);
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = 3;
            overlay.gameObject.SetActive(false);
            return overlay.gameObject;
        }

        [MenuItem("Tools/SpartaPlanet/Apply UI Revision")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Open SampleScene first.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Settings/FrontierUI.asset");
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "DebugResourceCanvas") UnityEngine.Object.DestroyImmediate(root);
            ConfigureStatus();
            ConfigureFlow();
            ConfigureSettings();
            var research = Find<ResearchHUD>();
            Delete(Get<GameObject>(research, "panel").transform, "ManageTurret");
            var arsenal = Find<ArsenalHUD>();
            var detail = Get<RectTransform>(arsenal, "detailPanel");
            Delete(detail, "Upgrade");
            Button("Recall", detail, "보관함으로 회수", new Vector2(0, -31), new Vector2(390, 44));
            detail.anchoredPosition = new Vector2(352, 18);
            Get<Button>(Find<StageHUD>(), "next").GetComponentInChildren<Text>(true).text = "행성 이동";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/applied.txt", "Status, restart/travel confirmations, speed settings, retired individual upgrade and development UI applied.");
        }

        private static void ConfigureStatus()
        {
            var hud = Find<BaseStatusHUD>();
            var root = (RectTransform)hud.transform;
            root.sizeDelta = new Vector2(330, 174);
            foreach (string name in new[] { "CollectorStatus", "ProgressFill", "ProgressFillTrack", "Power" }) Delete(root, name);
            var currency = Find<CurrencyHUD>();
            var oldFill = Get<Image>(currency, "progressFill");
            if (oldFill) { Delete(oldFill.transform.parent, oldFill.name + "Track"); UnityEngine.Object.DestroyImmediate(oldFill.gameObject); }
            Ref(currency, "progressFill", null);
            Ref(currency, "collectorStatus", null);
            var offline = Find<OfflineProgressHUD>();
            var oldPower = Get<Text>(offline, "power");
            if (oldPower) UnityEngine.Object.DestroyImmediate(oldPower.gameObject);
            Ref(offline, "power", null);
            Ref(hud, "collector", Find<ResourceCollector>());
            Ref(hud, "upgrades", Find<RunUpgradeManager>());
            var mining = Text("MiningSpeed", root, "채굴 속도  3.00초 / 주기", new Vector2(0, 12), new Vector2(298, 26), 15);
            var damage = Text("DamageMultiplier", root, "포탑 추가 공격력  +0%", new Vector2(0, -22), new Vector2(298, 26), 15);
            var speed = Text("FireRateMultiplier", root, "포탑 추가 공격속도  +0%", new Vector2(0, -56), new Vector2(298, 26), 15);
            mining.alignment = damage.alignment = speed.alignment = TextAnchor.MiddleLeft;
            Ref(hud, "miningSpeed", mining);
            Ref(hud, "damageMultiplier", damage);
            Ref(hud, "fireRateMultiplier", speed);
        }

        private static void ConfigureFlow()
        {
            var hud = Find<GameFlowHUD>();
            var root = hud.transform;
            var defeat = Get<GameObject>(hud, "defeatPanel").transform.Find("Panel");
            Delete(defeat, "Description");
            Get<Button>(hud, "restart").GetComponentInChildren<Text>(true).text = "게임 재시작";
            Delete(root, "ConfirmNewGame");
            var confirm = Modal("ConfirmNewGame", root, out var panel);
            Ref(hud, "confirmPanel", confirm);
            Ref(hud, "restartWarning", Text("Warning", panel, "기존 진행상황을 전부 초기화 합니다.", new Vector2(0, 40), new Vector2(560, 100), 24));
            Ref(hud, "cancelNewGame", Button("Cancel", panel, "취소", new Vector2(-140, -77), new Vector2(235, 48)));
            Ref(hud, "confirmNewGame", Button("Confirm", panel, "재시작", new Vector2(140, -77), new Vector2(235, 48)));
            var travel = Modal("TravelConfirmation", root, out panel);
            Ref(hud, "travelConfirmation", travel);
            Ref(hud, "travelQuestion", Text("Question", panel, "발견할 돌연변이 포인트: 0\n\n다음 행성으로 이동할까요?", new Vector2(0, 35), new Vector2(560, 135), 24));
            Ref(hud, "deferPlanet", Button("Defer", panel, "보류", new Vector2(-140, -77), new Vector2(235, 48)));
            Ref(hud, "movePlanet", Button("Move", panel, "이동", new Vector2(140, -77), new Vector2(235, 48)));
            var exit = Modal("ExitConfirmation", root, out panel);
            Ref(hud, "exitConfirmation", exit);
            Text("Question", panel, "게임을 종료할까요?", new Vector2(0, 35), new Vector2(560, 100), 24);
            Ref(hud, "cancelExit", Button("Cancel", panel, "취소", new Vector2(-140, -77), new Vector2(235, 48)));
            Ref(hud, "confirmExit", Button("Confirm", panel, "확인", new Vector2(140, -77), new Vector2(235, 48)));
        }

        private static void ConfigureSettings()
        {
            var save = Find<SaveHUD>();
            var flowHUD = Find<GameFlowHUD>();
            Ref(save, "flow", Find<GameFlowManager>());
            Delete(save.transform, "ResetConfirmation");
            Ref(save, "confirmation", Get<GameObject>(flowHUD, "confirmPanel"));
            Ref(save, "confirmButton", Get<Button>(flowHUD, "confirmNewGame"));
            Ref(save, "cancelButton", Get<Button>(flowHUD, "cancelNewGame"));
            var controls = (RectTransform)save.transform.Find("SaveControls");
            controls.sizeDelta = new Vector2(270, 254);
            Ref(save, "newGameButton", Button("NewGame", controls, "게임 재시작", new Vector2(0, 30), new Vector2(234, 44)));
            var speed = Button("Speed", controls, "배속  1배", new Vector2(0, -30), new Vector2(234, 44));
            Ref(save, "speedButton", speed);
            Ref(save, "speedLabel", speed.GetComponentInChildren<Text>());
            Ref(save, "exitButton", Button("Exit", controls, "게임 종료", new Vector2(0, -90), new Vector2(234, 44)));
            controls.gameObject.SetActive(false);
        }
    }
}
