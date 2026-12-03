using System;
using System.Collections;
using System.Collections.Generic;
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
    public static class GameplayPolishVerification
    {
        private const string Phase = "SpartaPlanet.GameplayPolish.Phase";
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();
        static GameplayPolishVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }
        public static void Begin()
        {
            Directory.CreateDirectory(GameplayPolishTools.Output + "/PlayerSaveProtection");
            foreach (string suffix in new[] { "", ".bak" })
            {
                string path = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.json" + suffix);
                if (File.Exists(path)) File.Copy(path, GameplayPolishTools.Output + "/PlayerSaveProtection/" + Path.GetFileName(path), true);
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.isDirty)
            {
                EditorSceneManager.SaveScene(scene, GameplayPolishTools.Output + "/Before-Verification.unity", true);
                EditorSceneManager.SaveScene(scene);
            }
            SessionState.SetBool("SpartaPlanet.Research.Test", true);
            SessionState.SetBool("SpartaPlanet.Save.Test", true);
            SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", true);
            SessionState.SetInt(Phase, 1);
            SessionState.SetString(Phase + ".Checks", "");
            EditorApplication.isPlaying = true;
        }
        private static void OnPlayMode(PlayModeStateChange state)
        {
            int phase = SessionState.GetInt(Phase, 0);
            if (phase == 0)
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                checks.Clear();
                checks.AddRange(SessionState.GetString(Phase + ".Checks", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
                deadline = EditorApplication.timeSinceStartup + 120;
                routine = phase == 1 ? Run() : Reload();
            }
            if (state == PlayModeStateChange.EnteredEditMode && phase == 2)
            {
                routine = null;
                EditorApplication.delayCall += () =>
                {
                    SessionState.SetBool("SpartaPlanet.Research.Test", true);
                    SessionState.SetBool("SpartaPlanet.Save.Test", true);
                    SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", true);
                    EditorApplication.isPlaying = true;
                };
            }
            if (state == PlayModeStateChange.EnteredEditMode && phase == 3)
            {
                SessionState.SetInt(Phase, 0);
                SessionState.SetBool("SpartaPlanet.Research.Test", false);
                SessionState.SetBool("SpartaPlanet.Save.Test", false);
                SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", false);
            }
        }
        private static void Tick()
        {
            if (routine == null || !EditorApplication.isPlaying)
                return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new Exception("Gameplay verification timed out.");
                var activeRoutine = routine;
                if (!activeRoutine.MoveNext() && ReferenceEquals(routine, activeRoutine))
                    routine = null;
            }
            catch (Exception error) { Finish(false, error.ToString()); }
        }
        private static void Check(bool value, string description)
        {
            if (!value)
                throw new Exception(description);
            checks.Add(description);
        }
        private static T Find<T>() where T : UnityEngine.Object => GameplayPolishTools.Find<T>();
        private static T Get<T>(UnityEngine.Object target, string field) where T : UnityEngine.Object => GameplayPolishTools.Get<T>(target, field);
        private static IEnumerator Capture(string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            ScreenCapture.CaptureScreenshot(GameplayPolishTools.Output + "/" + name + ".png");
            double until = EditorApplication.timeSinceStartup + 0.6;
            while (EditorApplication.timeSinceStartup < until)
                yield return null;
        }
        private static IEnumerator Run()
        {
            var flow = Find<GameFlowManager>();
            var stages = Find<StageManager>();
            var save = Find<SaveManager>();
            Check(save.SavePath.Contains(".Verification."), "First session uses isolated verification save");
            var wallet = Find<CurrencyManager>();
            var inventory = Find<TurretInventoryManager>();
            var hud = Find<ArsenalHUD>();
            var flowHUD = Find<GameFlowHUD>();
            var build = Find<TurretConstructionManager>();
            var station = Find<DefenseBase>();
            yield return null;
            Check(flow.State == GameFlowState.Title && stages.CurrentPlanet == 0 && !save.IsReady, "Title does not start, restore or overwrite gameplay before a button is pressed");
            Check(Get<GameObject>(flowHUD, "titlePanel").activeSelf && Time.timeScale == 0f, "Title artwork and buttons show before simulation");
            var capture = Capture("01-title");
            while (capture.MoveNext())
                yield return capture.Current;
            flow.NewGame();
            while (!flow.IsPlaying)
                yield return null;
            Check(save.IsReady && stages.CurrentPlanet == 1 && inventory.Count == 0, "New game starts a clean first planet");
            foreach (var beacon in Find<MapManager>().Beacons)
                beacon.enabled = false;
            foreach (var turret in BaseTurret.Active.ToArray())
                turret.enabled = false;

            var collector = Find<ResourceCollector>();
            collector.RestoreProgress(collector.Interval * 0.25f);
            var bar = Get<Image>(Find<CurrencyHUD>(), "progressFill");
            yield return null;
            double until = EditorApplication.timeSinceStartup + 0.6;
            while (EditorApplication.timeSinceStartup < until)
                yield return null;
            Check(!bar, "Mining progress bar remains removed after UI revision");
            collector.enabled = false;
            Time.timeScale = 0;
            Check(inventory.ImportProgress("{\"version\":1,\"items\":[{\"id\":\"first\",\"kind\":0,\"grade\":1,\"upgradeLevel\":1},{\"id\":\"second\",\"kind\":0,\"grade\":1,\"upgradeLevel\":1},{\"id\":\"third\",\"kind\":2,\"grade\":2,\"upgradeLevel\":1}]}"), "Old inventory save migrates to stable slot positions");
            hud.Toggle();
            hud.BeginItemDrag("first", new Vector2(850, 500));
            var ghost = Get<RectTransform>(hud, "dragGhost");
            var icon = Get<Image>(hud, "dragIcon");
            Vector3 oldPosition = ghost.position;
            hud.MoveItemDrag(new Vector2(1100, 650));
            Check(ghost.gameObject.activeSelf && icon.sprite && ghost.position != oldPosition, "Dragged turret icon follows the cursor");
            Check(!ghost.GetComponent<CanvasGroup>().blocksRaycasts, "Drag visual does not block slot drop targets");
            capture = Capture("02-drag");
            while (capture.MoveNext())
                yield return capture.Current;
            hud.DropOnSlot(8);
            Check(inventory.AtSlot(8)?.Id == "first" && inventory.AtSlot(0) == null, "Empty slot accepts a moved turret");
            hud.BeginItemDrag("first", Vector2.one * 500);
            hud.DropOnSlot(2);
            Check(inventory.AtSlot(2)?.Id == "first" && inventory.AtSlot(8)?.Id == "third", "Different turrets exchange positions");
            hud.BeginItemDrag("first", Vector2.one * 500);
            hud.DropOnSlot(1);
            Check(inventory.Count == 2 && inventory.AtSlot(1).Grade == 2 && inventory.AtSlot(2) == null, "Same type and grade merge into target slot");
            string savedInventory = inventory.ExportProgress();
            inventory.ClearProgress();
            Check(inventory.ImportProgress(savedInventory) && inventory.AtSlot(8)?.Id == "third", "Slot positions survive a save round trip");
            Check(hud.IsOpen, "Inventory remains open while rearranging and merging turrets");
            hud.ClickItem("third");
            Check(!hud.IsOpen && build.IsBuilding && build.PendingItemId == "third",
                "Selecting a stored turret hides inventory without cancelling placement");
            Check(!hud.TooltipVisible && !hud.IsDragging,
                "Placement hides inventory tooltip and drag overlay");
            hud.Toggle();
            Check(hud.IsOpen && !build.IsBuilding,
                "Reopening inventory cancels placement so another turret can be selected");
            hud.ClickItem("missing-turret");
            Check(hud.IsOpen && !build.IsBuilding,
                "Invalid turret selection keeps inventory open");
            hud.ClickItem("third");
            Check(!hud.IsOpen && build.IsBuilding, "Selecting another turret restarts placement with inventory closed");
            Vector2? valid = null;
            for (float y = -12; y <= 12 && !valid.HasValue; y += 0.5f)
                for (float x = -12; x <= 12 && !valid.HasValue; x += 0.5f)
                    if (build.CanPlace(build.PlanIndex(TurretKind.Chain), new Vector2(x, y), out _))
                        valid = new Vector2(x, y);
            Check(valid.HasValue, "A buildable map position exists");
            build.enabled = false;
            build.RefreshPreview(valid.Value, false);
            var preview = Get<SpriteRenderer>(build, "preview");
            Check(preview.enabled && preview.sprite == build.Plan(build.PlanIndex(TurretKind.Chain)).icon && preview.color.g > preview.color.r, "Valid placement shows a green turret silhouette");
            capture = Capture("03-placement");
            while (capture.MoveNext())
                yield return capture.Current;
            build.RefreshPreview(station.transform.position, false);
            Check(preview.color.r > preview.color.g, "Occupied placement shows a red turret silhouette");
            build.RefreshPreview(valid.Value, true);
            Check(!preview.enabled, "Placement silhouette hides over UI");
            build.enabled = true;
            build.Cancel();

            Time.timeScale = 1;
            var pool = Find<PoolManager>();
            var clone = pool.GetComponent<CClone>();
            var monsterPrefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_Normal.prefab");
            var monster = clone.Create(monsterPrefab, new Vector3(8, 8, 0), Quaternion.identity);
            monster.Initialize(null);
            Check(!monster.GetComponent<CHealthBar>().IsVisible, "Undamaged monster starts with a hidden health bar");
            monster.TakeDamage(1);
            Check(monster.GetComponent<CHealthBar>().IsVisible, "First damage reveals monster health bar");
            CPooledObject.Release(monster.gameObject);
            monster = clone.Create(monsterPrefab, new Vector3(8, 8, 0), Quaternion.identity);
            monster.Initialize(null);
            Check(!monster.GetComponent<CHealthBar>().IsVisible, "Pooled monster reuse hides health bar again");
            CPooledObject.Release(monster.gameObject);
            foreach (string name in new[] { "TurretBullet", "ExplosiveBullet", "ChainBullet" })
            {
                monster = clone.Create(monsterPrefab, new Vector3(8, 8, 0), Quaternion.identity);
                monster.Initialize(null);
                var prefab = AssetDatabase.LoadAssetAtPath<TurretBullet>("Assets/Prefabs/Bullet/" + name + ".prefab");
                var bullet = clone.Create(prefab, new Vector3(7.95f, 8, 0), Quaternion.identity);
                bullet.Configure(bullet.Kind, 1.5f, 3, 1, 1f, 0);
                bullet.Launch(monster, 1, 12, station);
                until = EditorApplication.timeSinceStartup + 1;
                while (bullet.gameObject.activeSelf && EditorApplication.timeSinceStartup < until)
                    yield return null;
                Check(!bullet.gameObject.activeSelf && monster.CurrentHP < monster.MaxHP, name + " hits with a sprite and returns to pool");
                var effect = UnityEngine.Object.FindAnyObjectByType<CImpactEffect>();
                Check(effect && effect.GetComponent<CPooledObject>().Owner == pool, name + " creates a pooled impact");
                float impactEnd = Time.time + 0.75f;
                while (Time.time < impactEnd)
                    yield return null;
                Check(!effect.gameObject.activeSelf, name + " impact returns after Animator playback");
                CPooledObject.Release(monster.gameObject);
                var effectPrefab = Get<CImpactEffect>(prefab.GetComponent<CImpactEmitter>(), "prefab");
                var reused = clone.Create(effectPrefab, Vector3.zero, Quaternion.identity);
                Check(reused == effect, name + " reuses the same impact instance");
                CPooledObject.Release(reused.gameObject);
            }
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 123);
            stages.AddStagePoints(300);
            int previousPlanet = stages.CurrentPlanet;
            int previousLevel = stages.StageLevel;
            double travelStart = EditorApplication.timeSinceStartup;
            flow.Travel();
            flow.ConfirmTravel();
            Check(flow.State == GameFlowState.Travelling && !build.CanAct, "Travel blocks gameplay and displays the transition screen");
            capture = Capture("04-travel");
            while (capture.MoveNext())
                yield return capture.Current;
            Check(stages.CurrentPlanet == previousPlanet && stages.StageLevel == previousLevel, "Existing stage remains intact during the transition image");
            while (!flow.IsPlaying)
                yield return null;
            Check(EditorApplication.timeSinceStartup - travelStart >= 2.9, "Travel waits approximately three real-time seconds");
            Check(stages.CurrentPlanet == previousPlanet + 1 && stages.StageLevel == 1 && wallet.GetBalance(CurrencyType.ResearchSpecimens) == 0, "Travel then advances planet and resets temporary progress");
            station.TakeDamage(int.MaxValue);
            Check(flow.State == GameFlowState.Defeat && Get<GameObject>(flowHUD, "defeatPanel").activeSelf && Time.timeScale == 0, "Base destruction pauses combat and opens defeat UI");
            capture = Capture("05-defeat");
            while (capture.MoveNext())
                yield return capture.Current;
            Get<Button>(flowHUD, "restart").onClick.Invoke();
            while (!flow.IsPlaying)
                yield return null;
            Check(stages.CurrentPlanet == 1 && stages.StageLevel == 1 && inventory.Count == 0 && station.CurrentHP == station.MaxHP, "Defeat restart fully resets progression and restores the base");
            foreach (var beacon in stages.Map.Beacons)
                beacon.enabled = false;
            collector.enabled = false;
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 321);
            Check(save.SaveNow(), "Verification fixture saves for a real restart");
            SessionState.SetString(Phase + ".Checks", string.Join("\n", checks));
            SessionState.SetInt(Phase, 2);
            EditorApplication.isPlaying = false;
        }
        private static IEnumerator Reload()
        {
            yield return null;
            Check(Find<SaveManager>().SavePath.Contains(".Verification."), "Restart uses isolated verification save");
            var flow = Find<GameFlowManager>();
            Check(flow.State == GameFlowState.Title && flow.CanContinue, "Actual restart returns to title with Load enabled");
            Get<Button>(Find<GameFlowHUD>(), "continueGame").onClick.Invoke();
            while (!flow.IsPlaying)
                yield return null;
            Check(Find<SaveManager>().LoadedExisting && Find<CurrencyManager>().GetBalance(CurrencyType.ResearchSpecimens) == 321, "Load button restores the saved currency without starting a fresh game");
            Finish(true);
        }
        [Serializable]
        private sealed class Result
        {
            public bool passed; public string error; public string[] checks;
        }
        private static void Finish(bool passed, string error = "")
        {
            Directory.CreateDirectory(GameplayPolishTools.Output);
            File.WriteAllText(GameplayPolishTools.Output + "/verification.json", JsonUtility.ToJson(new Result { passed = passed, error = error, checks = checks.ToArray() }, true));
            routine = null;
            SessionState.SetInt(Phase, 3);
            EditorApplication.isPlaying = false;
        }
    }
}

