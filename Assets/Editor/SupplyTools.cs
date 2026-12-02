using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class SupplyTools
    {
        public const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/SupplyInventory";
        internal const string TestKey = "SpartaPlanet.SupplyVerification";

        static SupplyTools()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(TestKey, false))
                { SessionState.SetBool(TestKey, false); SupplyVerification.Begin(); }
            };
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode
                || !File.Exists("Supply.request")) return;
            string command = File.ReadAllText("Supply.request").Trim();
            File.Delete("Supply.request");
            try
            {
                if (command == "setup") Setup();
                if (command == "verify") Verify();
                if (command == "preview")
                {
                    SessionState.SetBool(ResearchTools.TestKey, true);
                    SessionState.SetInt(ResearchTools.PhaseKey, 0);
                    SessionState.SetBool("SpartaPlanet.Supply.Preview", true);
                    SessionState.SetBool(TestKey, true);
                    EditorApplication.isPlaying = true;
                }
            }
            catch (Exception exception)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/error.txt", exception.ToString());
                Debug.LogException(exception);
            }
        }

        [MenuItem("Tools/SpartaPlanet/Set Up Supply and Turret Storage")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Open SampleScene first.");
            if (UnityEngine.Object.FindAnyObjectByType<TurretInventoryManager>())
                throw new InvalidOperationException("Supply storage is already installed; existing settings were not overwritten.");

            var wallet = UnityEngine.Object.FindAnyObjectByType<CurrencyManager>();
            var construction = UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var stage = UnityEngine.Object.FindAnyObjectByType<StageManager>();
            var hud = UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();
            if (!wallet || !construction || !stage || !hud) throw new InvalidOperationException("Required scene references missing.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-LiveScene.unity", true);
            ConfigureWallet(wallet);
            ConfigureRewards();
            CompactCurrencyHUD();

            var inventory = new GameObject("TurretInventoryManager").AddComponent<TurretInventoryManager>();
            Ref(inventory, "wallet", wallet);
            Ref(inventory, "construction", construction);
            Ref(construction, "inventory", inventory);
            Ref(stage, "inventory", inventory);
            var settings = new SerializedObject(construction);
            var plans = settings.FindProperty("plans");
            for (int i = 0; i < plans.arraySize; i++)
            {
                var plan = plans.GetArrayElementAtIndex(i);
                plan.FindPropertyRelative("supplyWeight").intValue = 1;
                var kind = (TurretKind)plan.FindPropertyRelative("kind").intValue;
                plan.FindPropertyRelative("icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(
                    kind == TurretKind.Explosive ? "Assets/Sprites/Square.png" : "Assets/Sprites/Circle.png");
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            BuildStorageHUD(hud, inventory, construction, wallet);
            var legacy = UnityEngine.Object.FindAnyObjectByType<WeaponInventoryManager>();
            if (legacy) legacy.gameObject.SetActive(false);
            var notice = UnityEngine.Object.FindAnyObjectByType<StageHUD>().transform.Find("StagePanel/ResetNotice");
            if (notice) notice.GetComponent<Text>().text = "Keep turrets + grades / Reset run upgrades + resources";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/setup.txt", "Supply inventory installed and saved in SampleScene: 24 slots, 5 grades, 5 SP per request; grade weights 75/20/5/0/0; equal unlocked-type weights. Existing research rewards retained separately.");
        }

        private static void ConfigureWallet(CurrencyManager wallet)
        {
            var s = new SerializedObject(wallet);
            var accounts = s.FindProperty("accounts");
            int minerals = accounts.GetArrayElementAtIndex(0).FindPropertyRelative("startingAmount").intValue;
            accounts.arraySize = 3;
            var types = new[] { CurrencyType.Iron, CurrencyType.SupplyPoints, CurrencyType.MutationPoints };
            var names = new[] { "Minerals", "Supply Points", "Research Data" };
            var colors = new[] { new Color(0.65f, 0.8f, 0.9f), new Color(1f, 0.72f, 0.3f), new Color(0.5f, 1f, 0.65f) };
            for (int i = 0; i < 3; i++)
            {
                var a = accounts.GetArrayElementAtIndex(i);
                a.FindPropertyRelative("type").intValue = (int)types[i];
                a.FindPropertyRelative("displayName").stringValue = names[i];
                a.FindPropertyRelative("color").colorValue = colors[i];
                a.FindPropertyRelative("startingAmount").intValue = i == 0 ? minerals : 0;
                a.FindPropertyRelative("balance").intValue = 0;
                a.FindPropertyRelative("totalEarned").longValue = 0;
            }
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureRewards()
        {
            foreach (var collector in UnityEngine.Object.FindObjectsByType<ResourceCollector>())
            {
                var reward = new SerializedObject(collector.GetComponent<CReward>());
                reward.FindProperty("currency").intValue = (int)CurrencyType.Iron;
                reward.FindProperty("additionalRewards").arraySize = 0;
                reward.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (string name in new[] { "Normal", "Heavy", "Splitter", "Fragment" })
            {
                string path = ArsenalSetup.PrefabPath("Monster_" + name);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var reward = new SerializedObject(root.GetComponent<CReward>());
                    int previousAmount = reward.FindProperty("amount").intValue;
                    reward.FindProperty("currency").intValue = (int)CurrencyType.SupplyPoints;
                    var extra = reward.FindProperty("additionalRewards");
                    extra.arraySize = 1;
                    extra.GetArrayElementAtIndex(0).FindPropertyRelative("currency").intValue = (int)CurrencyType.MutationPoints;
                    extra.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = previousAmount;
                    reward.ApplyModifiedPropertiesWithoutUndo();
                    root.GetComponent<CWeaponDrop>().enabled = false;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        private static void CompactCurrencyHUD()
        {
            var hud = UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>();
            var panel = (RectTransform)hud.transform.Find("ResourcePanel");
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, 266);
            var s = new SerializedObject(hud);
            var rows = s.FindProperty("rows");
            rows.arraySize = 3;
            var types = new[] { CurrencyType.Iron, CurrencyType.SupplyPoints, CurrencyType.MutationPoints };
            var names = new[] { "Minerals", "Supply Points", "Research Data" };
            for (int i = 0; i < 3; i++)
            {
                var row = rows.GetArrayElementAtIndex(i);
                row.FindPropertyRelative("type").intValue = (int)types[i];
                ((Text)row.FindPropertyRelative("label").objectReferenceValue).text = names[i];
            }
            for (int i = 3; i < 5; i++)
                foreach (string prefix in new[] { "Row", "Accent", "Name", "Amount" })
                    if (panel.Find(prefix + i)) panel.Find(prefix + i).gameObject.SetActive(false);
            foreach (string name in new[] { "TotalEarned", "CollectorStatus", "ProgressTrack", "ProgressFill" })
            {
                var rect = (RectTransform)panel.Find(name);
                rect.anchoredPosition += Vector2.up * 84;
            }
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void Ref(UnityEngine.Object owner, string property, UnityEngine.Object value)
        { var s = new SerializedObject(owner); s.FindProperty(property).objectReferenceValue = value; s.ApplyModifiedPropertiesWithoutUndo(); }
        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
            => ResearchTools.Rect(name, parent, x, y, w, h);
        private static Text Label(string name, Transform parent, float x, float y, float w, float h, string value, int size = 14)
            => ResearchTools.Label(name, parent, x, y, w, h, value, size);
        private static Button Button(string name, Transform parent, float x, float y, float w, float h, string value)
            => ResearchTools.Button(name, parent, x, y, w, h, value);
        private static RectTransform Panel(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = Rect(name, parent, x, y, w, h);
            rect.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.045f, 0.075f, 0.98f);
            return rect;
        }

        private static TurretInventorySlot SlotPrefab()
        {
            const string path = "Assets/Prefabs/TurretInventorySlot.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<TurretInventorySlot>(path);
            if (existing) return existing;
            var root = Rect("TurretInventorySlot", null, 0, 0, 58, 76);
            var background = root.gameObject.AddComponent<Image>();
            var slot = root.gameObject.AddComponent<TurretInventorySlot>();
            var icon = Rect("Icon", root, 17, 5, 24, 24).gameObject.AddComponent<Image>();
            icon.raycastTarget = false;
            var title = Label("Type", root, 1, 30, 56, 14, "EMPTY", 9);
            var grade = Label("Grade", root, 1, 44, 56, 14, "", 10);
            var status = Label("State", root, 1, 59, 56, 14, "", 8);
            title.alignment = grade.alignment = status.alignment = TextAnchor.MiddleCenter;
            Ref(slot, "background", background); Ref(slot, "icon", icon);
            Ref(slot, "title", title); Ref(slot, "grade", grade); Ref(slot, "status", status);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path).GetComponent<TurretInventorySlot>();
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        private static void BuildStorageHUD(ArsenalHUD hud, TurretInventoryManager inventory, TurretConstructionManager build, CurrencyManager wallet)
        {
            Undo.RegisterFullObjectHierarchyUndo(hud.gameObject, "Replace build and weapon UI with turret storage");
            foreach (Transform child in hud.transform.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
            if (!hud.GetComponent<CClone>()) hud.gameObject.AddComponent<CClone>();
            hud.GetComponent<Canvas>().sortingOrder = 60;
            Ref(hud, "inventory", inventory); Ref(hud, "construction", build); Ref(hud, "wallet", wallet);
            var toggle = Button("StorageToggle", hud.transform, -206, -16, 190, 36, "SUPPLY & STORAGE");
            var toggleRect = (RectTransform)toggle.transform;
            toggleRect.anchorMin = toggleRect.anchorMax = new Vector2(1, 1);
            toggleRect.anchoredPosition = new Vector2(-206, -16);
            Ref(hud, "toggleButton", toggle);

            var panel = Panel("InventoryPanel", hud.transform, 0, 0, 410, 480);
            panel.anchorMin = panel.anchorMax = new Vector2(1, 1);
            panel.anchoredPosition = new Vector2(-426, -62);
            Ref(hud, "inventoryPanel", panel.gameObject);
            Ref(hud, "capacityLabel", Label("Capacity", panel, 14, 10, 340, 28, "TURRET STORAGE   0 / 24", 17));
            Ref(hud, "closeButton", Button("Close", panel, 370, 10, 26, 26, "X"));
            var supply = Button("RequestSupply", panel, 14, 46, 382, 36, "REQUEST SUPPLY / 5 SP");
            Ref(hud, "supplyButton", supply); Ref(hud, "supplyLabel", supply.GetComponentInChildren<Text>());
            Label("Hint", panel, 14, 88, 382, 36, "Click: place / Drag: same type + grade to merge\nDeployed turrets count toward capacity. Recall to merge.", 11);
            var viewport = Rect("Viewport", panel, 14, 130, 382, 326);
            viewport.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.07f, 0.1f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Slots", viewport, 0, 0, 382, 326);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(58, 76); grid.spacing = new Vector2(6, 6);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 6;
            grid.childAlignment = TextAnchor.UpperLeft;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            Ref(hud, "slotRoot", content);
            var prefab = SlotPrefab(); Ref(hud, "slotPrefab", prefab);
            var hs = new SerializedObject(hud); var slots = hs.FindProperty("slots"); slots.arraySize = inventory.Capacity;
            for (int i = 0; i < inventory.Capacity; i++)
            {
                var slot = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, content);
                slot.name = "Slot_" + (i + 1).ToString("00");
                slots.GetArrayElementAtIndex(i).objectReferenceValue = slot.GetComponent<TurretInventorySlot>();
            }
            hs.ApplyModifiedPropertiesWithoutUndo();
            Ref(hud, "messageLabel", Label("Message", panel, 14, 458, 382, 20, "Defeat enemies to earn Supply Points.", 11));

            var detail = Panel("TurretDetails", hud.transform, 20, 0, 300, 142);
            detail.anchorMin = detail.anchorMax = new Vector2(0, 0);
            detail.anchoredPosition = new Vector2(20, 158);
            Ref(hud, "detailPanel", detail);
            Ref(hud, "detailText", Label("Stats", detail, 12, 8, 276, 48, "SELECTED TURRET", 14));
            Ref(hud, "upgradeButton", Button("Upgrade", detail, 12, 62, 276, 30, "UPGRADE / MINERALS"));
            Ref(hud, "recallButton", Button("Recall", detail, 12, 100, 276, 30, "RECALL TO STORAGE"));

            var tooltip = Panel("TurretTooltip", hud.transform, 0, 0, 310, 218);
            tooltip.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            Ref(hud, "tooltip", tooltip);
            Ref(hud, "tooltipText", Label("Info", tooltip, 12, 10, 286, 198, "Hover a turret to see its stats.", 13));
            var ghost = Panel("DragPreview", hud.transform, 0, 0, 146, 36);
            ghost.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            Ref(hud, "dragGhost", ghost);
            Ref(hud, "dragText", Label("Label", ghost, 8, 0, 130, 36, "TURRET G1", 12));
            panel.gameObject.SetActive(false); detail.gameObject.SetActive(false);
            tooltip.gameObject.SetActive(false); ghost.gameObject.SetActive(false);
        }

        [MenuItem("Tools/SpartaPlanet/Verify Supply and Turret Storage")]
        public static void Verify()
        {
            if (ProgressionTools.WarnLegacyVerification()) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!UnityEngine.Object.FindAnyObjectByType<TurretInventoryManager>())
                throw new InvalidOperationException("Install supply storage first.");
            SessionState.SetBool(ResearchTools.TestKey, true);
            SessionState.SetInt(ResearchTools.PhaseKey, 0);
            PlayerPrefs.DeleteKey("SpartaPlanet.Turrets.v1.Verification");
            PlayerPrefs.DeleteKey("SpartaPlanet.Research.v1.Verification");
            SessionState.SetBool(TestKey, true);
            EditorApplication.isPlaying = true;
        }
    }
}
