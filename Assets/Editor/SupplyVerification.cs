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
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class SupplyVerification
    {
        private static IEnumerator routine;
        private static readonly List<string> checks = new List<string>();
        private static double deadline;
        private static Mouse testMouse;
        private const string ReloadKey = "SpartaPlanet.Supply.Reload";
        static SupplyVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ReloadKey, false))
                    EditorApplication.delayCall += () =>
                    {
                        SessionState.SetBool(ResearchTools.TestKey, true);
                        SessionState.SetBool(SupplyTools.TestKey, true);
                        EditorApplication.isPlaying = true;
                    };
            };
        }
        public static void Begin()
        {
            Application.runInBackground = true;
            checks.Clear();
            deadline = EditorApplication.timeSinceStartup + 90;
            routine = Run();
        }
        private static void Tick()
        {
            if (routine == null || !EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Verification timed out.");
                if (!routine.MoveNext()) routine = null;
            }
            catch (Exception e)
            {
                if (testMouse != null) { InputSystem.RemoveDevice(testMouse); testMouse = null; }
                routine = null; SessionState.SetBool(ReloadKey, false);
                Write(false, e.ToString()); EditorApplication.isPlaying = false;
            }
        }
        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool condition, string description)
        { if (!condition) throw new Exception(description); checks.Add(description); }
        private static void Write(bool passed, string error = "")
        {
            Directory.CreateDirectory(SupplyTools.Output);
            File.WriteAllText(SupplyTools.Output + "/verification.json", JsonUtility.ToJson(new Result { passed = passed, error = error, checks = checks.ToArray() }, true));
        }
        [Serializable] private sealed class Result { public bool passed; public string error; public string[] checks; }
        private static void Freeze()
        {
            foreach (var beacon in UnityEngine.Object.FindObjectsByType<MonsterBeacon>()) beacon.enabled = false;
            foreach (var monster in Monster.Active.ToArray()) CPooledObject.Release(monster.gameObject);
            foreach (var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>()) turret.enabled = false;
            Find<ResourceCollector>().enabled = false;
        }
        private static string Item(string id, int kind, int grade, int level = 1)
            => "{\"id\":\"" + id + "\",\"kind\":" + kind + ",\"grade\":" + grade + ",\"upgradeLevel\":" + level + "}";
        private static void Seed(TurretInventoryManager inventory, params string[] items)
        { Check(inventory.ImportProgress("{\"version\":1,\"items\":[" + string.Join(",", items) + "]}"), "Import valid test fixture"); }
        private static Vector2 FreePosition(TurretConstructionManager build, int plan)
        {
            for (float y = -15; y <= 15; y += .5f)
                for (float x = -15; x <= 15; x += .5f)
                    if (build.CanPlace(plan, new Vector2(x, y), out _)) return new Vector2(x, y);
            throw new Exception("No valid placement position.");
        }
        private static IEnumerator Run()
        {
            var stage = Find<StageManager>();
            while (!stage.Ready) yield return null;
            Freeze();
            var inventory = Find<TurretInventoryManager>();
            var build = Find<TurretConstructionManager>();
            var wallet = Find<CurrencyManager>();
            var hud = Find<ArsenalHUD>();
            var station = Find<DefenseBase>();
            if (SessionState.GetBool("SpartaPlanet.Supply.Preview", false))
            {
                SessionState.SetBool("SpartaPlanet.Supply.Preview", false);
                Seed(inventory, Item("previewA", 0, 1), Item("previewB", 0, 1), Item("previewC", 1, 2), Item("previewD", 2, 3));
                wallet.TryAdd(CurrencyType.ResearchSpecimens, 100);
                wallet.TryAdd(CurrencyType.Iron, 200);
                hud.Toggle();
                yield break;
            }
            if (SessionState.GetBool(ReloadKey, false))
            {
                SessionState.SetBool(ReloadKey, false);
                var saved = inventory.Find("merged");
                Check(saved != null && saved.Grade == 2 && !saved.IsDeployed && inventory.Count == 5, "Ownership and grades loaded after a real Play Mode restart");
                Check(PlayerPrefs.HasKey("SpartaPlanet.Turrets.v1.Verification"), "Tests use isolated save key");
                string previous = File.ReadAllText(SupplyTools.Output + "/phase1.json");
                checks.InsertRange(0, JsonUtility.FromJson<Result>(previous).checks);
                hud.Toggle();
                yield return null;
                Check(build.TryDeploy("merged", FreePosition(build, 0), out var previewTurret), "Saved turret can be placed after restart");
                previewTurret.enabled = false;
                hud.ShowTooltip("merged", new Vector2(Screen.width - 160, Screen.height - 180));
                yield return null;
                ScreenCapture.CaptureScreenshot(SupplyTools.Output + "/storage-preview.png");
                float captureAt = Time.realtimeSinceStartup + .5f;
                while (Time.realtimeSinceStartup < captureAt) yield return null;
                Write(true);
                EditorApplication.isPlaying = false;
                yield break;
            }
            Check(wallet.AccountCount == 3, "Only Minerals, 연구표본 and Research Data accounts are active");
            int specimensBefore = wallet.GetBalance(CurrencyType.ResearchSpecimens);
            int ironBefore = wallet.GetBalance(CurrencyType.Iron);
            Find<ResourceCollector>().GetComponent<CReward>().Grant();
            Check(wallet.GetBalance(CurrencyType.Iron) > ironBefore && wallet.GetBalance(CurrencyType.ResearchSpecimens) == specimensBefore, "Mining grants only minerals");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArsenalSetup.PrefabPath("Monster_Normal")).GetComponent<Monster>();
            var monster = build.GetComponent<CClone>().Create(prefab, new Vector3(100, 100), Quaternion.identity);
            monster.Initialize(station);
            int researchBefore = wallet.GetBalance(CurrencyType.MutationPoints);
            int reward = monster.GetComponent<CReward>().Amount;
            monster.TakeDamage(100000); monster.TakeDamage(100000);
            Check(wallet.GetBalance(CurrencyType.ResearchSpecimens) == specimensBefore + reward && wallet.GetBalance(CurrencyType.MutationPoints) == researchBefore + reward, "A kill pays separate supply and research rewards exactly once");
            Check(!monster.GetComponent<CWeaponDrop>().enabled, "Legacy weapon drops are disabled");
            wallet.TrySpend(CurrencyType.ResearchSpecimens, wallet.GetBalance(CurrencyType.ResearchSpecimens));
            wallet.TryAdd(CurrencyType.Iron, 10000);
            wallet.TryAdd(CurrencyType.MutationPoints, 1000);
            Check(!inventory.TryRequestSupply(out _) && inventory.Count == 0, "Minerals and research cannot pay for supply");
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 1000);
            var settings = new SerializedObject(inventory);
            var weights = settings.FindProperty("gradeWeights");
            for (int i = 0; i < weights.arraySize; i++) weights.GetArrayElementAtIndex(i).intValue = i == 0 ? 1 : 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < build.PlanCount; i++) build.Plan(i).supplyWeight = build.Plan(i).kind == TurretKind.Basic ? 1 : 0;
            ironBefore = wallet.GetBalance(CurrencyType.Iron); researchBefore = wallet.GetBalance(CurrencyType.MutationPoints);
            hud.Toggle(); hud.SupplyButton.onClick.Invoke();
            Check(inventory.Count == 1 && wallet.GetBalance(CurrencyType.ResearchSpecimens) == 1000 - inventory.ResearchSpecimenCost, "Supply UI grants one turret and charges only research specimens");
            for (int i = 1; i < inventory.Capacity; i++) Check(inventory.TryRequestSupply(out _), "Supply acquisition " + (i + 1));
            specimensBefore = wallet.GetBalance(CurrencyType.ResearchSpecimens);
            Check(!inventory.TryRequestSupply(out _) && inventory.Count == inventory.Capacity && wallet.GetBalance(CurrencyType.ResearchSpecimens) == specimensBefore, "Full storage rejects requests without spending");
            Check(inventory.Items.Select(item => item.Id).Distinct().Count() == inventory.Count, "Every owned turret has a unique identity");
            Check(wallet.GetBalance(CurrencyType.Iron) == ironBefore && wallet.GetBalance(CurrencyType.MutationPoints) == researchBefore, "Supply never spends minerals or research");

            Seed(inventory, Item("inputSource", 0, 1), Item("inputTarget", 0, 1));
            Canvas.ForceUpdateCanvases();
            testMouse = InputSystem.AddDevice<Mouse>("SupplyVerificationMouse");
            var inputSource = (RectTransform)hud.Slots[0].transform;
            var inputTarget = (RectTransform)hud.Slots[1].transform;
            Vector2 start = RectTransformUtility.WorldToScreenPoint(null, inputSource.TransformPoint(inputSource.rect.center));
            Vector2 finish = RectTransformUtility.WorldToScreenPoint(null, inputTarget.TransformPoint(inputTarget.rect.center));
            int until;
            InputSystem.QueueStateEvent(testMouse, new MouseState { position = start });
            until = Time.frameCount + 3; while (Time.frameCount < until) yield return null;
            Check(hud.TooltipVisible, "Input System pointer hover reaches the visible slot through UI raycasting");
            InputSystem.QueueStateEvent(testMouse, new MouseState { position = start }.WithButton(MouseButton.Left));
            until = Time.frameCount + 3; while (Time.frameCount < until) yield return null;
            InputSystem.QueueStateEvent(testMouse, new MouseState { position = Vector2.Lerp(start, finish, .7f) }.WithButton(MouseButton.Left));
            until = Time.frameCount + 3; while (Time.frameCount < until) yield return null;
            Check(hud.IsDragging, "Input System held movement starts an inventory drag");
            InputSystem.QueueStateEvent(testMouse, new MouseState { position = finish }.WithButton(MouseButton.Left));
            until = Time.frameCount + 3; while (Time.frameCount < until) yield return null;
            InputSystem.QueueStateEvent(testMouse, new MouseState { position = finish });
            until = Time.frameCount + 3; while (Time.frameCount < until) yield return null;
            Check(inventory.Count == 1 && inventory.Find("inputTarget").Grade == 2 && !build.IsBuilding, "Input System release on matching slot merges through actual UI input processing");
            InputSystem.RemoveDevice(testMouse); testMouse = null;
            Seed(inventory, Item("source", 0, 1), Item("merged", 0, 1), Item("other", 1, 1), Item("higher", 0, 2), Item("maxA", 0, 5), Item("maxB", 0, 5));
            Check(!inventory.TryMerge("source", "source") && !inventory.TryMerge("source", "other") && !inventory.TryMerge("source", "higher") && !inventory.TryMerge("maxA", "maxB") && inventory.Count == 6, "Self, type mismatch, grade mismatch and max-grade merges are rejected");
            yield return null;
            var sourceSlot = hud.Slots.First(s => s.ItemId == "source");
            var targetSlot = hud.Slots.First(s => s.ItemId == "merged");
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = new Vector2(Screen.width - 180, Screen.height - 200) };
            ExecuteEvents.Execute(sourceSlot.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(sourceSlot.gameObject, pointer, ExecuteEvents.beginDragHandler);
            Check(hud.IsDragging && build.InventoryDragging, "Dragging a stored icon locks world dragging");
            ExecuteEvents.Execute(targetSlot.gameObject, pointer, ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(sourceSlot.gameObject, pointer, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(sourceSlot.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Check(inventory.Count == 5 && inventory.Find("source") == null && inventory.Find("merged").Grade == 2 && !build.IsBuilding && !hud.IsDragging, "Actual pointer drag/drop merges two items and does not also click-place");
            targetSlot = hud.Slots.First(s => s.ItemId == "merged");
            ExecuteEvents.Execute(targetSlot.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Check(hud.TooltipVisible && hud.Describe("merged").Contains("G2") && hud.Describe("merged").Contains("Damage:"), "Hover exposes turret grade, stats and controls");
            ExecuteEvents.Execute(targetSlot.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Check(!hud.TooltipVisible, "Tooltip closes on pointer exit");
            ExecuteEvents.Execute(targetSlot.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(targetSlot.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Check(build.PendingItemId == "merged", "Clicking stored icon enters placement");
            var position = FreePosition(build, 0);
            Check(build.TryDeploy("merged", position, out var built), "Owned turret deploys on valid map ground");
            built.enabled = false;
            Check(built.Grade == 2 && built.Damage == build.Plan(0).prefab.PreviewDamage(2, 1), "Grade multiplier applies to actual turret damage");
            Check(!build.TryDeploy("merged", position + Vector2.right * 3, out _) && !build.TryDeploy("higher", position, out _), "Duplicate deployment and overlapping placement rejected");
            Check(hud.Slots.First(s => s.ItemId == "merged").StatusText == "DEPLOYED", "Deployed inventory icon is visibly marked");
            Check(!inventory.TryMerge("merged", "higher"), "Deployed turret cannot merge");
            Check(built.TryUpgrade(wallet) && inventory.Find("merged").UpgradeLevel == built.Level, "Mineral upgrades synchronize with inventory ownership");
            int level = built.Level;
            Check(inventory.TryRecall("merged") && !inventory.Find("merged").IsDeployed && inventory.Find("merged").UpgradeLevel == level, "Recall preserves grade and run upgrade level");
            yield return null;
            Check(build.TryDeploy("merged", position, out built) && built.Level == level, "Re-deployment restores run upgrades");
            built.enabled = false;
            int count = inventory.Count;
            researchBefore = wallet.GetBalance(CurrencyType.MutationPoints);
            stage.NextStage();
            Check(!inventory.TryRequestSupply(out _) && !inventory.TryMerge("maxA", "maxB"), "Transition locks supply and merging");
            while (!stage.Ready) yield return null;
            Freeze();
            Check(inventory.Count == count && inventory.Find("merged").Grade == 2 && inventory.Items.All(i => !i.IsDeployed && i.UpgradeLevel == 1), "Planet travel retains ownership and grades, clears placement and resets run levels");
            Check(wallet.GetBalance(CurrencyType.ResearchSpecimens) == 0 && wallet.GetBalance(CurrencyType.MutationPoints) == researchBefore, "Travel resets supply while retaining research");
            var exported = inventory.ExportProgress();
            Check(!inventory.ImportProgress("{\"version\":1,\"items\":[" + Item("dup", 0, 1) + "," + Item("dup", 0, 1) + "]}") && inventory.ExportProgress() == exported, "Invalid duplicate save identities cannot replace inventory");
            station.TakeDamage(100000);
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 100);
            Check(!inventory.TryRequestSupply(out _) && !build.BeginPlacement("merged") && !inventory.TryMerge("maxA", "maxB"), "Defeat locks supply, placement and merging");
            station.RestoreHealth();
            inventory.SaveProgress();
            Write(true);
            File.Copy(SupplyTools.Output + "/verification.json", SupplyTools.Output + "/phase1.json", true);
            SessionState.SetBool(ReloadKey, true);
            EditorApplication.isPlaying = false;
        }
    }
}
