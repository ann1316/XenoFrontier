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

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class UIRevisionVerification
    {
        private const string Key = "SpartaPlanet.UIRevision.Test";
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();
        private static readonly List<string> errors = new List<string>();
        private static string Output => UIRevisionTools.Output;
        static UIRevisionVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }
        private static T Find<T>() where T : UnityEngine.Object => UIRevisionTools.Find<T>();
        private static T Get<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object => UIRevisionTools.Get<T>(owner, field);
        private static void Click(UnityEngine.Object owner, string field) => Get<Button>(owner, field).onClick.Invoke();
        private static void Check(bool passed, string description)
        {
            if (!passed) throw new Exception(description);
            checks.Add(description);
        }
        private static void Flags()
        {
            SessionState.SetBool("SpartaPlanet.Research.Test", true);
            SessionState.SetBool("SpartaPlanet.Save.Test", true);
            SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", true);
        }
        [MenuItem("Tools/SpartaPlanet/Verify UI Revision and Shutdown")]
        public static void Begin()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new Exception("Save scene changes first.");
            Directory.CreateDirectory(Output + "/PlayerSaveProtection");
            foreach (string suffix in new[] { "", ".bak" })
            {
                string file = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.json" + suffix);
                if (File.Exists(file)) File.Copy(file, Output + "/PlayerSaveProtection/" + Path.GetFileName(file), true);
            }
            // Delete only this explicit disposable fixture, never a player save.
            string fixture = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.Verification.json");
            foreach (string suffix in new[] { "", ".bak", ".reset", ".tmp" })
                if (File.Exists(fixture + suffix)) File.Delete(fixture + suffix);
            SessionState.SetString(Key + ".Checks", "");
            SessionState.SetInt(Key, 1);
            Flags();
            EditorApplication.isPlaying = true;
        }
        private static void OnPlayMode(PlayModeStateChange state)
        {
            int phase = SessionState.GetInt(Key, 0);
            if (phase == 0) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                checks.Clear();
                checks.AddRange(SessionState.GetString(Key + ".Checks", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
                errors.Clear();
                Application.logMessageReceived += Log;
                Application.runInBackground = true;
                deadline = EditorApplication.timeSinceStartup + 120;
                routine = phase == 1 ? FreshGame() : ReloadAndQuit();
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                routine = null;
                Application.logMessageReceived -= Log;
                EditorApplication.delayCall += () =>
                {
                    try
                    {
                        Check(errors.Count == 0, "No project runtime exceptions during playback or shutdown");
                        Check(!SaveManager.Instance && !GameFlowManager.Instance && !PoolManager.Instance && !CurrencyManager.Instance
                            && !StageManager.Instance && !RunUpgradeManager.Instance && !PermanentUpgradeManager.Instance,
                            "Manager static references clear after Play Mode stops");
                        Check(Monster.Active.Count == 0 && BaseTurret.Active.Count == 0 && CBuildFootprint.Active.Count == 0,
                            "Monster, turret and footprint registries empty after shutdown");
                        Check(GeneratedTextures() == 0 && GeneratedMaterials() == 0, "Generated terrain texture/material objects released after shutdown");
                        Check(Resources.FindObjectsOfTypeAll<CPooledObject>().All(o => EditorUtility.IsPersistent(o)), "No runtime pooled object survives shutdown");
                        ProtectPlayerSave();
                        if (phase == 2)
                        {
                            SessionState.SetString(Key + ".Checks", string.Join("\n", checks));
                            Flags();
                            EditorApplication.isPlaying = true;
                        }
                        else if (phase == 3) Finish(true, "");
                    }
                    catch (Exception error) { Finish(false, error.ToString()); }
                };
            }
        }
        private static void Log(string condition, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error) && stack.Contains("Assets/Script")) errors.Add(condition);
        }
        private static void Tick()
        {
            if (routine == null || !EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Verification timed out.");
                if (!routine.MoveNext()) routine = null;
            }
            catch (Exception error) { Finish(false, error.ToString()); }
        }
        private static void ProtectPlayerSave()
        {
            foreach (string backup in Directory.GetFiles(Output + "/PlayerSaveProtection"))
            {
                string actual = Path.Combine(Application.persistentDataPath, Path.GetFileName(backup));
                Check(File.Exists(actual) && File.ReadAllBytes(actual).SequenceEqual(File.ReadAllBytes(backup)), "Player save unchanged: " + Path.GetFileName(backup));
            }
        }
        private static int GeneratedTextures() => Resources.FindObjectsOfTypeAll<Texture2D>().Count(x => x.name == "Generated Road Mask" && !EditorUtility.IsPersistent(x));
        private static int GeneratedMaterials() => Resources.FindObjectsOfTypeAll<Material>().Count(x => x.name == "Generated Terrain Surface" && !EditorUtility.IsPersistent(x));
        private static IEnumerator Capture(string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            ScreenCapture.CaptureScreenshot(Output + "/" + name + ".png");
            double until = EditorApplication.timeSinceStartup + .5;
            while (EditorApplication.timeSinceStartup < until) yield return null;
        }
        private static void StopCombat()
        {
            foreach (var beacon in Find<MapManager>().Beacons) beacon.enabled = false;
            foreach (var turret in BaseTurret.Active.ToArray()) turret.enabled = false;
        }
        private static IEnumerator FreshGame()
        {
            yield return null;
            var flow = Find<GameFlowManager>();
            var hud = Find<GameFlowHUD>();
            var save = Find<SaveManager>();
            var settings = Find<SaveHUD>();
            var stages = Find<StageManager>();
            Check(save.SavePath.Contains(".Verification."), "Fresh session uses an isolated verification file");
            Check(!save.HasProgressData && !flow.CanContinue && !Get<Button>(hud, "continueGame").interactable, "First launch without a save disables Load");
            Click(hud, "continueGame");
            Check(flow.State == GameFlowState.Title && !save.IsReady && !File.Exists(save.SavePath), "Direct Load invocation without a save does nothing");
            Click(hud, "newGame");
            Check(flow.State != GameFlowState.RestartConfirmation && !Get<GameObject>(hud, "confirmPanel").activeSelf, "New game without history skips the reset confirmation");
            while (!flow.IsPlaying) yield return null;
            StopCombat();
            Check(save.IsReady && stages.CurrentPlanet == 1, "First new game initializes normally");
            Check(!GameObject.Find("DebugResourceCanvas") && typeof(SaveManager).Assembly.GetType("DebugResourceHUD") == null, "Development resource UI and runtime component removed");
            Check(!Get<Image>(Find<CurrencyHUD>(), "progressFill"), "Mining progress bar is no longer connected or displayed");
            Check(!Get<GameObject>(Find<ResearchHUD>(), "panel").transform.Find("ManageTurret"), "Upgrade panel no longer has base turret selection");
            Check(!Get<RectTransform>(Find<ArsenalHUD>(), "detailPanel").Find("Upgrade"), "Individual turret upgrade button removed");
            var wallet = Find<CurrencyManager>();
            var starter = Find<DefenseBase>().GetComponentInChildren<BaseTurret>();
            int damage = starter.Damage;
            starter.SetLevel(12);
            int money = wallet.GetBalance(CurrencyType.Iron);
            Check(starter.Level == 1 && starter.Damage == damage && !starter.TryUpgrade(wallet) && money == wallet.GetBalance(CurrencyType.Iron), "Legacy level and upgrade APIs cannot increase stats or spend minerals");
            var build = Find<TurretConstructionManager>();
            for (int i = 0; i < build.PlanCount; i++)
            {
                var prefab = build.Plan(i).prefab;
                Check(prefab.PreviewDamage(2, 1) == prefab.PreviewDamage(2, 20), prefab.Kind + " damage ignores retired individual level");
                if (prefab.Kind == TurretKind.Slow)
                    Check(prefab.GetComponent<CSlowAura>().PreviewRadius(2, 1) == prefab.GetComponent<CSlowAura>().PreviewRadius(2, 20), "Slow radius ignores retired individual level");
            }
            wallet.TryAdd(CurrencyType.Iron, 10000);
            var upgrades = Find<RunUpgradeManager>();
            foreach (var definition in upgrades.Catalog) Check(upgrades.TryPurchase(definition), "Global upgrade remains purchasable: " + definition.id);
            yield return null;
            var status = Find<BaseStatusHUD>();
            Check(Get<Text>(status, "miningSpeed").text.Contains(Find<ResourceCollector>().Interval.ToString("0.00")), "Status shows the actual upgraded mining interval");
            Check(Get<Text>(status, "damageMultiplier").text.Contains(((upgrades.DamageMultiplier - 1) * 100).ToString("0.#")), "Status shows global additional damage percentage");
            Check(Get<Text>(status, "fireRateMultiplier").text.Contains(((upgrades.FireRateMultiplier - 1) * 100).ToString("0.#")), "Status shows global additional fire-rate percentage");
            settings.GetComponent<CUIFoldout>().Toggle();
            var capture = Capture("01-status-settings"); while (capture.MoveNext()) yield return capture.Current;
            foreach (float speed in new[] { 1.5f, 2f, 1f, 1.5f, 2f })
            {
                Click(settings, "speedButton");
                Check(flow.PlaybackSpeed == speed && Time.timeScale == speed, "Speed button cycles to " + speed);
            }
            flow.SetOverlayPaused(true);
            flow.CycleSpeed();
            Check(Time.timeScale == 0, "Speed changes never resume an offline modal pause");
            flow.SetOverlayPaused(false);
            Check(Time.timeScale == flow.PlaybackSpeed, "Closing a paused overlay restores selected speed");
            flow.CycleSpeed(); flow.CycleSpeed();
            stages.AddStagePoints(300);
            int planet = stages.CurrentPlanet, reward = stages.MutationReward;
            float elapsed = Find<ResourceCollector>().Elapsed;
            Click(Find<StageHUD>(), "next");
            Check(flow.State == GameFlowState.TravelConfirmation && Time.timeScale == 0 && !build.CanAct, "Planet button pauses and opens a decision UI");
            Check(Get<Text>(hud, "travelQuestion").text.Contains(reward.ToString("N0")) && Get<Text>(hud, "travelQuestion").text.Contains("다음 행성으로 이동할까요?"), "Travel confirmation displays current mutation reward and exact question");
            capture = Capture("02-travel-confirmation"); while (capture.MoveNext()) yield return capture.Current;
            Check(stages.CurrentPlanet == planet && Mathf.Approximately(elapsed, Find<ResourceCollector>().Elapsed), "Pending travel does not advance the map or mining timer");
            Click(hud, "deferPlanet");
            Check(flow.IsPlaying && stages.CurrentPlanet == planet && Time.timeScale == 2, "Defer resumes the same planet at selected speed");
            flow.Travel();
            double start = EditorApplication.timeSinceStartup;
            Click(hud, "movePlanet");
            while (!flow.IsPlaying) yield return null;
            Check(EditorApplication.timeSinceStartup - start >= 2.9 && stages.CurrentPlanet == planet + 1, "Confirmed travel waits three real seconds even at double speed");
            Check(wallet.GetBalance(CurrencyType.MutationPoints) == reward && Time.timeScale == 2, "Travel pays displayed reward once and restores speed");
            StopCombat();
            yield return null; yield return null;
            Check(GeneratedTextures() == 1 && GeneratedMaterials() == 1, "Map replacement releases old generated texture and material");
            Click(settings, "newGameButton");
            Check(flow.State == GameFlowState.RestartConfirmation && Time.timeScale == 0 && Get<Text>(hud, "restartWarning").text == "모든 진행상황이 초기화됩니다. 게임을 다시 시작할까요?", "Settings restart shows exact wording and pauses");
            Check(!Get<GameObject>(hud, "titlePanel").activeSelf,
                "In-game restart confirmation retains the gameplay background");
            capture = Capture("03-restart-confirmation"); while (capture.MoveNext()) yield return capture.Current;
            Click(hud, "cancelNewGame");
            Check(flow.IsPlaying && Time.timeScale == 2 && stages.CurrentPlanet == planet + 1, "Cancel restart preserves progress and selected speed");
            Find<DefenseBase>().TakeDamage(int.MaxValue);
            Check(flow.State == GameFlowState.Defeat && !Get<GameObject>(hud, "defeatPanel").transform.Find("Panel/Description"), "Defeat description removed and defeat screen appears");
            Check(Get<Button>(hud, "restart").GetComponentInChildren<Text>().text == "게임 재시작", "Defeat button uses simplified text");
            Click(hud, "restart");
            while (!flow.IsPlaying) yield return null;
            StopCombat();
            Check(stages.CurrentPlanet == 1 && wallet.GetBalance(CurrencyType.MutationPoints) == 0, "Defeat restart clears progression");
            Find<ResourceCollector>().enabled = false;
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 321);
            Check(save.SaveNow(), "Fixture saved before restart");
            SessionState.SetString(Key + ".Checks", string.Join("\n", checks));
            SessionState.SetInt(Key, 2);
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator ReloadAndQuit()
        {
            yield return null;
            var flow = Find<GameFlowManager>();
            var hud = Find<GameFlowHUD>();
            var save = Find<SaveManager>();
            Check(save.SavePath.Contains(".Verification.") && flow.CanContinue, "Second session uses the fixture and enables Load");
            Click(hud, "newGame");
            Check(flow.State == GameFlowState.RestartConfirmation && Get<Text>(hud, "restartWarning").text == "기존 진행상황을 전부 초기화 합니다.", "Existing history triggers the requested title reset warning");
            Check(Get<GameObject>(hud, "titlePanel").activeInHierarchy,
                "Title artwork remains visible behind the new-game confirmation");
            Check(!Get<Button>(hud, "newGame").interactable && !Get<Button>(hud, "continueGame").interactable,
                "Title buttons cannot receive input behind the confirmation");
            Check(Get<GameObject>(hud, "confirmPanel").transform.GetSiblingIndex()
                > Get<GameObject>(hud, "titlePanel").transform.GetSiblingIndex(),
                "New-game confirmation renders above the title background");
            var titleCapture = Capture("05-title-restart-confirmation");
            while (titleCapture.MoveNext()) yield return titleCapture.Current;
            Click(hud, "cancelNewGame");
            Check(flow.State == GameFlowState.Title && Time.timeScale == 0, "Cancel title reset returns to title without starting gameplay");
            Check(Get<GameObject>(hud, "titlePanel").activeInHierarchy && Get<Button>(hud, "newGame").interactable,
                "Cancel restores title buttons while retaining the title artwork");
            Click(hud, "continueGame");
            while (!flow.IsPlaying) yield return null;
            StopCombat();
            Check(save.LoadedExisting && Find<CurrencyManager>().GetBalance(CurrencyType.ResearchSpecimens) == 321, "Load restores the saved resource balance");
            Check(!Get<GameObject>(hud, "titlePanel").activeSelf, "Entering gameplay hides the title background");
            var settings = Find<SaveHUD>();
            Click(settings, "speedButton");
            Click(settings, "exitButton");
            Check(flow.State == GameFlowState.ExitConfirmation && Time.timeScale == 0, "Exit opens its confirmation and pauses");
            Check(Get<GameObject>(hud, "exitConfirmation").GetComponentInChildren<Text>().text == "게임을 종료할까요?", "Exit confirmation uses requested question");
            var capture = Capture("04-exit-confirmation"); while (capture.MoveNext()) yield return capture.Current;
            Click(hud, "cancelExit");
            Check(flow.IsPlaying && Time.timeScale == 1.5f, "Cancel exit restores selected speed");
            // Populate the pool so shutdown verification checks both active and stored instances.
            var pool = Find<PoolManager>();
            var monsterPrefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_Normal.prefab");
            var monster = pool.GetComponent<CClone>().Create(monsterPrefab, new Vector3(8, 8, 0), Quaternion.identity);
            monster.Initialize(null);
            var effect = pool.GetComponent<CClone>().Create(AssetDatabase.LoadAssetAtPath<CImpactEffect>("Assets/Prefabs/Bullet/Impact_Basic.prefab"), Vector3.zero, Quaternion.identity);
            CPooledObject.Release(effect.gameObject);
            Check(pool.ActiveCount > 0 && pool.StoredCount > 0, "Shutdown fixture contains active and stored pooled objects");
            Find<CurrencyManager>().TryAdd(CurrencyType.ResearchSpecimens, 12);
            Click(settings, "exitButton");
            SessionState.SetInt(Key, 3);
            Click(hud, "confirmExit");
            var saved = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(save.SavePath));
            var payload = JsonUtility.FromJson<SaveManager.Progress>(saved.payload);
            Check(payload.accounts.Single(a => a.type == CurrencyType.ResearchSpecimens).balance == 333, "Confirmed exit saves updated currency before stopping Play Mode");
            SessionState.SetString(Key + ".Checks", string.Join("\n", checks));
        }
        [Serializable]
        private sealed class Result { public bool passed; public string error; public string[] checks; }
        [Serializable]
        private sealed class SaveEnvelope { public string payload; }
        private static void Finish(bool passed, string error)
        {
            routine = null;
            Application.logMessageReceived -= Log;
            SessionState.SetInt(Key, 0);
            File.WriteAllText(Output + "/verification.json", JsonUtility.ToJson(new Result { passed = passed, error = error, checks = checks.ToArray() }, true));
            // Keep flags through runtime OnApplicationQuit/OnDestroy, clear only after stop.
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += ClearFlags;
            }
            else ClearFlags();
        }
        private static void ClearFlags()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.delayCall += ClearFlags; return; }
            SessionState.SetBool("SpartaPlanet.Research.Test", false);
            SessionState.SetBool("SpartaPlanet.Save.Test", false);
            SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", false);
        }
    }
}
