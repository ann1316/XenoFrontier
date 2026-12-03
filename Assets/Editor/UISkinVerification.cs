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
                    if (SessionState.GetBool(PendingKey, false))
                    {
                        SessionState.SetBool(ResearchTools.TestKey, false);
                        SessionState.SetBool(SaveTools.TestKey, false);
                    }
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
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 10000);
            wallet.TryAdd(CurrencyType.MutationPoints, 10000);
            var inventory = Find<TurretInventoryManager>();
            var hud = Find<ArsenalHUD>();
            var research = Find<ResearchHUD>();
            var build = Find<TurretConstructionManager>();
            var run = Find<RunUpgradeManager>();
            var permanent = Find<PermanentUpgradeManager>();
            run.ResetAll();
            permanent.ResetAll();
            VerifyResearchSpecimens(wallet, inventory, permanent);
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
            int before = wallet.GetBalance(CurrencyType.ResearchSpecimens);
            CheckClickable(hud.SupplyButton, "Supply button receives pointer input without overlays");
            hud.SupplyButton.onClick.Invoke();
            Check(inventory.Count == 9 && wallet.GetBalance(CurrencyType.ResearchSpecimens) == before - inventory.ResearchSpecimenCost, "Supply button grants turret and charges exact cost");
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

        private static void VerifyResearchSpecimens(CurrencyManager wallet, TurretInventoryManager inventory, PermanentUpgradeManager permanent)
        {
            Check((int)CurrencyType.ResearchSpecimens == 5, "Renamed currency retains the saved numeric ID 5");
            var account = Enumerable.Range(0, wallet.AccountCount).Select(wallet.GetAccount)
                .Single(a => a.type == CurrencyType.ResearchSpecimens);
            Check(account.displayName == "연구표본", "Wallet uses the research specimen display name");
            Check(inventory.ResearchSpecimenCost == 5, "Existing serialized request cost survives the field rename");
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI_ResearchSpecimen.png");
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Settings/FrontierUI.asset");
            Check(icon && theme.Icon(1) == icon, "Currency theme uses the fossil specimen icon");

            var legacy = ReadLegacySpecimenFixture().offline;
            Check(Math.Abs(legacy.researchSpecimensPerKill - 2.75) < 0.000001, "Old checksummed JSON reward rate migrates without changing the source save");
            string currentJson = JsonUtility.ToJson(legacy);
            Check(currentJson.Contains("researchSpecimensPerKill") && !currentJson.Contains("supplyPerKill"), "New snapshots serialize only the new field name");

            var definition = permanent.Catalog.Single(d => d.effects.Any(e => e.kind == SpartaPlanet.Research.ResearchEffectKind.ResearchSpecimenReward));
            Check(permanent.ImportProgress("{\"version\":2,\"points\":10000,\"earned\":10000,\"entries\":[{\"id\":\"mutation_supply_reward\",\"level\":5}]}"), "Existing upgrade save imports");
            Check(permanent.Level(definition) == 5 && Mathf.Approximately(permanent.ResearchSpecimenMultiplier, 1.5f), "Purchased specimen reward levels remain active after rename");
            var rewardObject = new GameObject("Specimen Reward Verification");
            try
            {
                var reward = rewardObject.AddComponent<CReward>();
                var data = new SerializedObject(reward);
                data.FindProperty("currency").intValue = (int)CurrencyType.ResearchSpecimens;
                data.FindProperty("amount").intValue = 10;
                data.ApplyModifiedPropertiesWithoutUndo();
                int before = wallet.GetBalance(CurrencyType.ResearchSpecimens);
                Check(reward.Grant() && wallet.GetBalance(CurrencyType.ResearchSpecimens) == before + 15, "Monster reward applies the preserved specimen multiplier");
            }
            finally
            {
                UnityEngine.Object.Destroy(rewardObject);
                permanent.ResetAll();
            }
            var save = Find<SaveManager>();
            var fixture = save.Capture();
            var start = new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);
            fixture.savedUtc = start.ToString("O");
            fixture.hasOfflineSnapshot = true;
            fixture.offline.combatPower = 100;
            fixture.offline.researchSpecimensPerKill = legacy.researchSpecimensPerKill;
            var result = OfflineProgressCalculator.Calculate(fixture, start.AddMinutes(10), Find<OfflineProgressManager>().Settings);
            Check(result.researchSpecimens > 0, "Migrated rate still earns research specimens during offline settlement");
            var hud = Find<ArsenalHUD>();
            Check(hud.SupplyButton.GetComponentInChildren<Text>().text.Contains("연구표본"), "Request button displays the new resource name");
            foreach (var label in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Check(!System.Text.RegularExpressions.Regex.IsMatch(label.text, @"Supply\s+Points|보급\s*(포인트|점수)|\bSP\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
                    "No retired currency text on " + label.name);
            }
        }

        [Serializable]
        private sealed class SpecimenEnvelope
        {
            public int version = 1;
            public string payload;
            public string checksum;
        }

        private static SaveManager.Progress ReadLegacySpecimenFixture()
        {
            var save = Find<SaveManager>();
            var fixture = save.Capture();
            fixture.offline.researchSpecimensPerKill = 2.75;
            string payload = JsonUtility.ToJson(fixture).Replace("\"researchSpecimensPerKill\"", "\"supplyPerKill\"");
            string checksum;
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                checksum = Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
            }
            string path = Path.Combine(UISkinTools.Output, "legacy-specimen-fixture.json");
            Directory.CreateDirectory(UISkinTools.Output);
            string original = JsonUtility.ToJson(new SpecimenEnvelope { payload = payload, checksum = checksum });
            File.WriteAllText(path, original);
            var reader = typeof(SaveManager).GetMethod("TryRead", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            object[] arguments = { path, null };
            Check((bool)reader.Invoke(save, arguments), "Real save reader accepts the old checksummed payload");
            Check(File.ReadAllText(path) == original, "Loading does not rewrite the legacy save file");
            return (SaveManager.Progress)arguments[1];
        }
    }
}
