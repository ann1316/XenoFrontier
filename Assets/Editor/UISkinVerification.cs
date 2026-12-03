using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class UISkinVerification
    {
        private const string PendingKey = "SpartaPlanet.UISkin.Test";
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();

        static UISkinVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
                {
                    deadline = EditorApplication.timeSinceStartup + 90;
                    checks.Clear();
                    routine = Run();
                }
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    routine = null;
                    SessionState.SetBool(PendingKey, false);
                }
            };
        }

        [MenuItem("Tools/SpartaPlanet/Verify Frontier UI")]
        public static void Begin()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save scene changes before verification.");
            SessionState.SetBool(ResearchTools.TestKey, true);
            SessionState.SetBool(SaveTools.TestKey, false);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (routine == null || !EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("UI verification timed out.");
                if (!routine.MoveNext()) routine = null;
            }
            catch (Exception error)
            {
                Finish(false, error.ToString());
            }
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool value, string description)
        {
            if (!value) throw new Exception(description);
            checks.Add(description);
        }

        private static void Finish(bool passed, string error = "")
        {
            Directory.CreateDirectory(UISkinTools.Output);
            File.WriteAllText(Path.Combine(UISkinTools.Output, "verification.json"), JsonUtility.ToJson(new Result { passed = passed, checks = checks.ToArray(), error = error }, true));
            routine = null;
            EditorApplication.isPlaying = false;
        }

        [Serializable] private sealed class Result
        {
            public bool passed;
            public string[] checks;
            public string error;
        }

        private static IEnumerator Capture(string name)
        {
            Canvas.ForceUpdateCanvases();
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(UISkinTools.Output, name + ".png"));
            double until = EditorApplication.timeSinceStartup + 1;
            while (EditorApplication.timeSinceStartup < until) yield return null;
            Check(File.Exists(Path.Combine(UISkinTools.Output, name + ".png")), name + " screenshot saved");
        }

        private static void CheckClickable(Button button, string description)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button, description);
        }

        private static IEnumerator Run()
        {
            var stage = Find<StageManager>();
            while (!stage || !stage.Ready) yield return null;
            foreach (var beacon in UnityEngine.Object.FindObjectsByType<MonsterBeacon>()) beacon.enabled = false;
            foreach (var monster in Monster.Active.ToArray()) CPooledObject.Release(monster.gameObject);
            foreach (var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>()) turret.enabled = false;
            Find<ResourceCollector>().enabled = false;
            Check(!SaveManager.Instance && !Find<SaveManager>().enabled, "Player save manager is disabled for isolated verification");
            var wallet = Find<CurrencyManager>();
            wallet.TryAdd(CurrencyType.Iron, 100000);
            wallet.TryAdd(CurrencyType.SupplyPoints, 10000);
            wallet.TryAdd(CurrencyType.MutationPoints, 10000);
            var inventory = Find<TurretInventoryManager>();
            var hud = Find<ArsenalHUD>();
            var research = Find<ResearchHUD>();
            var build = Find<TurretConstructionManager>();
            var run = Find<RunUpgradeManager>();
            var permanent = Find<PermanentUpgradeManager>();
            run.ResetAll();
            permanent.ResetAll();
            string[] items = Enumerable.Range(0, 8).Select(i => "{\"id\":\"ui" + i + "\",\"kind\":" + (i < 2 ? 0 : i % 4) + ",\"grade\":" + (i < 2 ? 1 : 1 + i % 4) + ",\"upgradeLevel\":1}").ToArray();
            Check(inventory.ImportProgress("{\"version\":1,\"items\":[" + string.Join(",", items) + "]}"), "Test inventory imported");
            yield return null;
            Check(UnityEngine.Object.FindObjectsByType<CUIFrame>().Length > 10, "Scene uses shared sliced sprite frames");
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Settings/FrontierUI.asset");
            Check(theme && theme.Font && theme.Font.HasCharacter('광'), "Korean UI font contains required glyphs");
            var capture = Capture("01-hud");
            while (capture.MoveNext()) yield return capture.Current;
            hud.Toggle();
            yield return null;
            Check(hud.IsOpen && hud.Slots.Count == 24, "Storage opens with 24 slots");
            Check(hud.Slots[0].GetComponent<CUIFrame>() != null, "Runtime slots use themed prefab");
            int before = wallet.GetBalance(CurrencyType.SupplyPoints);
            CheckClickable(hud.SupplyButton, "Supply button receives pointer input without overlays");
            hud.SupplyButton.onClick.Invoke();
            Check(inventory.Count == 9 && wallet.GetBalance(CurrencyType.SupplyPoints) == before - inventory.SupplyCost, "Supply button grants turret and charges exact cost");
            hud.ShowTooltip("ui0", new Vector2(Screen.width * .6f, Screen.height * .6f));
            Check(hud.TooltipVisible, "Turret information tooltip opens");
            capture = Capture("02-storage");
            while (capture.MoveNext()) yield return capture.Current;
            hud.HideTooltip();
            hud.BeginItemDrag("ui0", Vector2.one * 200);
            hud.DropItem("ui1");
            Check(inventory.Count == 8 && inventory.Items.Any(i => i.Kind == TurretKind.Basic && i.Grade == 2), "Drag merge creates higher grade turret");
            hud.EndItemDrag();
            hud.ClickItem("ui2");
            Check(build.PendingItemId == "ui2", "Storage click starts placement");
            Vector2? position = null;
            for (float y = -15; y <= 15 && !position.HasValue; y += .5f)
                for (float x = -15; x <= 15 && !position.HasValue; x += .5f)
                    if (build.CanPlace(build.PlanIndex(inventory.Find("ui2").Kind), new Vector2(x, y), out _)) position = new Vector2(x, y);
            Check(position.HasValue && build.TryDeploy("ui2", position.Value, out _), "Stored turret deploys on valid terrain");
            if (!hud.IsOpen) hud.Toggle();
            yield return null;
            Check(hud.Slots.Any(s => s.ItemId == "ui2" && s.StatusText == "배치 중"), "Deployed slot shows deployment state");
            hud.Close();
            build.Cancel();
            build.Select(null);
            research.ShowRunUpgrades();
            research.Toggle();
            yield return null;
            Check(research.IsOpen && research.Rows.Count(r => r.gameObject.activeSelf) == 3, "Run upgrade tab shows three upgrades");
            var row = research.Rows.First(r => !r.IsPermanent);
            CheckClickable(row.PurchaseButton, "Upgrade button receives pointer input without overlays");
            int level = run.Level(row.Definition);
            before = wallet.GetBalance(CurrencyType.Iron);
            row.PurchaseButton.onClick.Invoke();
            Check(run.Level(row.Definition) == level + 1 && wallet.GetBalance(CurrencyType.Iron) < before, "Run upgrade button spends minerals and upgrades");
            capture = Capture("03-run-upgrades");
            while (capture.MoveNext()) yield return capture.Current;
            research.ShowMutations();
            yield return null;
            Check(research.Rows.Count(r => r.gameObject.activeSelf) == 2, "Mutation tab shows two permanent upgrades");
            row = research.Rows.First(r => r.IsPermanent);
            level = permanent.Level(row.Definition);
            before = wallet.GetBalance(CurrencyType.MutationPoints);
            row.PurchaseButton.onClick.Invoke();
            Check(permanent.Level(row.Definition) == level + 1 && wallet.GetBalance(CurrencyType.MutationPoints) < before, "Mutation button spends mutation points and upgrades");
            capture = Capture("04-mutations");
            while (capture.MoveNext()) yield return capture.Current;
            hud.Toggle();
            Check(hud.IsOpen && !research.IsOpen, "Storage closes upgrade panel to avoid overlap");
            hud.Close();
            Finish(true);
        }
    }
}
