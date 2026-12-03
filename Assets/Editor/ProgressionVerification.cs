using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class ProgressionVerification
    {
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();
        static ProgressionVerification() => EditorApplication.update += Tick;

        public static void Begin()
        {
            checks.Clear();
            checks.AddRange(SessionState.GetString("SpartaPlanet.Growth.Checks", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
            deadline = EditorApplication.timeSinceStartup + 100;
            Application.runInBackground = true;
            Time.timeScale = 0;
            routine = Run();
        }

        private static void Tick()
        {
            if (routine == null || !EditorApplication.isPlaying)
                return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new Exception("Growth verification timeout.");
                if (!routine.MoveNext())
                    routine = null;
            }
            catch (Exception exception)
            {
                routine = null;
                Finish(false, exception.ToString());
            }
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool valid, string message)
        {
            if (!valid)
                throw new Exception(message);
            checks.Add(message);
        }

        private static void Next(int phase)
        {
            SessionState.SetString("SpartaPlanet.Growth.Checks", string.Join("\n", checks));
            SessionState.SetInt(ProgressionTools.PhaseKey, phase);
            EditorApplication.isPlaying = false;
        }

        private static void Finish(bool passed, string error = "")
        {
            Directory.CreateDirectory(ProgressionTools.Output);
            File.WriteAllText(ProgressionTools.Output + "/verification.json", JsonUtility.ToJson(new Result { passed = passed, error = error, checks = checks.ToArray() }, true));
            SessionState.SetInt(ProgressionTools.PhaseKey, 0);
            SessionState.SetBool(SaveTools.TestKey, false);
            Time.timeScale = 1;
            EditorApplication.isPlaying = false;
        }

        [Serializable] private sealed class Result { public bool passed; public string error; public string[] checks; }

        private static void Freeze()
        {
            foreach (var beacon in Find<StageManager>().Map.Beacons)
                beacon.enabled = false;
            foreach (var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>())
                turret.enabled = false;
            Find<ResourceCollector>().enabled = false;
        }

        private static long TotalPoints(StageManager stages)
        {
            long level = stages.StageLevel - 1;
            return level * 100 + level * (level - 1) / 2 * 50 + stages.StagePoints;
        }

        private static Monster Spawn(string name, Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Monster>(CombatEditorTypes.PrefabPath("Monster_" + name));
            var clone = Find<TurretConstructionManager>().GetComponent<CClone>();
            var instance = clone.Create(prefab, position, Quaternion.identity);
            instance.Initialize(null);
            instance.ConfigureRoute(null, Find<StageManager>().StageLevel);
            return instance;
        }

        private static void ClearEnemies()
        {
            foreach (var monster in Monster.Active.ToArray())
                CPooledObject.Release(monster.gameObject);
            foreach (var bullet in UnityEngine.Object.FindObjectsByType<TurretBullet>())
                CPooledObject.Release(bullet.gameObject);
        }

        private static Vector2 FreePosition(TurretConstructionManager build, int plan)
        {
            for (float y = -15; y < 15; y += .5f)
                for (float x = -15; x < 15; x += .5f)
                    if (build.CanPlace(plan, new Vector2(x, y), out _))
                        return new Vector2(x, y);
            throw new Exception("No free building space.");
        }

        private static IEnumerator Run()
        {
            var stages = Find<StageManager>();
            var save = Find<SaveManager>();
            while (!save.IsReady)
                yield return null;
            Freeze();
            var wallet = Find<CurrencyManager>();
            var run = Find<RunUpgradeManager>();
            var mutation = Find<PermanentUpgradeManager>();
            var collector = Find<ResourceCollector>();
            var build = Find<TurretConstructionManager>();
            var inventory = Find<TurretInventoryManager>();
            var station = Find<DefenseBase>();
            var starter = station.GetComponentInChildren<BaseTurret>();
            var hud = Find<ResearchHUD>();
            int phase = SessionState.GetInt(ProgressionTools.PhaseKey, 0);

            if (phase == 2)
            {
                Check(save.LoadedExisting && stages.StageLevel == 4 && stages.StagePoints == 23 && stages.CurrentPlanet == 2,
                    "Restart restores planet index separately from stage level and partial points");
                Check(run.RepeatLevels == 3 && Math.Abs(run.DamageMultiplier - 1.1f) < .001f && Math.Abs(run.FireRateMultiplier - 1.1f) < .001f,
                    "Temporary upgrades survive restarting the same planet");
                Check(mutation.Level(mutation.Catalog[0]) == 2 && mutation.Level(mutation.Catalog[1]) == 1,
                    "Mutation upgrade levels and effects survive restart");
                Check(inventory.Find("saved").IsDeployed && inventory.Find("saved").Grade == 3,
                    "Owned turret deployment and grade survive the new progression save");
                Check(Math.Abs(wallet.GetAccount(1).Remainder - .6) < .0001,
                    "Fractional supply rewards survive save/reload");
                int before = wallet.GetBalance(CurrencyType.MutationPoints);
                stages.NextPlanet();
                while (!save.IsReady)
                    yield return null;
                Freeze();
                Check(wallet.GetBalance(CurrencyType.MutationPoints) == before + 3 && stages.StageLevel == 1 && stages.StagePoints == 0 && run.RepeatLevels == 0,
                    "Travel after loading pays level reward once and resets only run growth");
                Check(mutation.RepeatLevels == 3 && inventory.Count == 1,
                    "Travel retains mutations and turret ownership");
                Check(save.ResetAllProgress(), "Full reset is available after the new progression changes");
                while (!save.IsReady)
                    yield return null;
                Freeze();
                Check(run.RepeatLevels == 0 && mutation.RepeatLevels == 0 && wallet.GetBalance(CurrencyType.MutationPoints) == 0 && inventory.Count == 0,
                    "Full reset clears run upgrades, mutations, mutation balance and turrets");
                Next(3);
                yield break;
            }

            if (phase == 3)
            {
                Check(save.LoadedExisting && stages.StageLevel == 1 && stages.StagePoints == 0 && stages.CurrentPlanet == 1 && run.RepeatLevels == 0 && mutation.RepeatLevels == 0,
                    "Reset progress stays reset after a real restart");
                Check(save.SavePath.Contains(".Verification."), "All destructive tests used isolated verification saves");
                Finish(true);
                yield break;
            }

            Check(run.Catalog.Count == 3 && mutation.Catalog.Count == 2 && hud.Rows.Count == 5,
                "The old research catalog is replaced by exactly 3 run and 2 mutation upgrades");
            Check(Enumerable.Range(0, build.PlanCount).All(build.IsPlanUnlocked), "All turret types including slow are eligible for supply");
            string originalMutation = mutation.ExportProgress();
            string legacyResearch = "{\"version\":1,\"points\":7,\"earned\":500,\"explosive\":true,\"entries\":[{\"id\":\"mining_speed\",\"level\":2},{\"id\":\"base_damage\",\"level\":1},{\"id\":\"base_fire_rate\",\"level\":1},{\"id\":\"base_range\",\"level\":1},{\"id\":\"slow_turret\",\"level\":1},{\"id\":\"base_explosive\",\"level\":1}]}";
            Check(mutation.ImportProgress(legacyResearch) && wallet.GetBalance(CurrencyType.MutationPoints) == 212 && mutation.RepeatLevels == 0 && !mutation.BaseExplosiveEnabled,
                "All six retired researches refund their original cost and lose their effects during v1 migration");
            string migratedMutation = mutation.ExportProgress();
            Check(mutation.ImportProgress(migratedMutation) && wallet.GetBalance(CurrencyType.MutationPoints) == 212 && wallet.GetTotalEarned(CurrencyType.MutationPoints) == 500,
                "Reloading migrated v2 research never refunds the investment twice");
            Check(!mutation.ImportProgress("{\"version\":1,\"entries\":[{\"id\":\"base_damage\",\"level\":1},{\"id\":\"base_damage\",\"level\":1}]}") && wallet.GetBalance(CurrencyType.MutationPoints) == 212,
                "Malformed duplicate legacy research is rejected without altering the wallet");
            Check(mutation.ImportProgress(originalMutation), "Restore the isolated fixture after migration checks");
            long points = TotalPoints(stages);
            wallet.TryAdd(CurrencyType.Iron, 100);
            wallet.TryAdd(CurrencyType.ResearchSpecimens, 10);
            Check(TotalPoints(stages) == points, "Debug wallet changes do not grant mining/kill stage points");
            int minerals = wallet.GetBalance(CurrencyType.Iron);
            collector.Produce();
            Check(wallet.GetBalance(CurrencyType.Iron) == minerals + 5 && stages.StagePoints == 5,
                "Actual mining grants points equal to collected minerals");
            stages.AddStagePoints(95);
            Check(stages.StageLevel == 2 && stages.StagePoints == 0 && stages.RequiredStagePoints == 150,
                "Crossing a threshold increases stage level and carries the remainder");

            string[] names = { "Normal", "Heavy", "Splitter", "Fragment" };
            int[] awards = { 10, 25, 15, 3 };
            int mutationBefore = wallet.GetBalance(CurrencyType.MutationPoints);
            for (int i = 0; i < names.Length; i++)
            {
                var enemy = Spawn(names[i], new Vector3(100, 100));
                points = TotalPoints(stages);
                enemy.TakeDamage(1000000);
                enemy.TakeDamage(1000000);
                Check(TotalPoints(stages) == points + awards[i], names[i] + " pays its configured stage points once");
                points = TotalPoints(stages);
                ClearEnemies();
                Check(TotalPoints(stages) == points, "Pool cleanup does not award stage points");
            }
            Check(wallet.GetBalance(CurrencyType.MutationPoints) == mutationBefore, "Kills never directly grant mutation currency");
            var scalingEnemy = Spawn("Normal", new Vector3(100, 100));
            scalingEnemy.TakeDamage(5);
            float oldRatio = scalingEnemy.CurrentHP / (float)scalingEnemy.MaxHP;
            int oldHP = scalingEnemy.MaxHP;
            float oldSpeed = scalingEnemy.MoveSpeed;
            float oldInterval = stages.Map.Beacons[0].SpawnInterval;
            stages.AddStagePoints(stages.RequiredStagePoints - stages.StagePoints);
            Check(scalingEnemy.MaxHP > oldHP && scalingEnemy.MoveSpeed > oldSpeed && Math.Abs(scalingEnemy.CurrentHP / (float)scalingEnemy.MaxHP - oldRatio) < .04f,
                "Stage growth updates active monster base-derived stats while preserving health ratio");
            oldHP = scalingEnemy.MaxHP;
            scalingEnemy.ApplyStageLevel(stages.StageLevel);
            Check(scalingEnemy.MaxHP == oldHP, "Reapplying difficulty never compounds monster stats");
            Check(stages.Map.Beacons[0].SpawnInterval < oldInterval && stages.MiningMultiplier > 1,
                "Spawn frequency and mining yield scale with stage level");
            minerals = wallet.GetBalance(CurrencyType.Iron);
            collector.Produce();
            Check(wallet.GetBalance(CurrencyType.Iron) > minerals + 5, "Higher stages actually produce more minerals per cycle");
            ClearEnemies();

            wallet.TryAdd(CurrencyType.Iron, 5000);
            float oldFire = starter.EffectiveInterval;
            float oldMining = collector.Interval;
            int oldDamage = starter.Damage;
            foreach (var definition in run.Catalog)
                Check(run.TryPurchase(definition), "Buy run upgrade: " + definition.id);
            Check(starter.Damage == Mathf.RoundToInt(oldDamage * 1.1f) && Math.Abs(starter.EffectiveInterval - oldFire / 1.1f) < .001f && Math.Abs(collector.Interval - oldMining / 1.1f) < .001f,
                "Run upgrades affect all damage, all attack speed and mining interval");
            Check(build.Plan(0).prefab.Damage == 11, "Ordinary turret prefabs receive the shared run damage effect too");
            points = TotalPoints(stages);
            Check(!mutation.TryPurchase(mutation.Catalog[0]), "Minerals cannot pay for mutation upgrades");
            wallet.TryAdd(CurrencyType.MutationPoints, 50);
            Check(mutation.TryPurchase(mutation.Catalog[0]) && mutation.TryPurchase(mutation.Catalog[1]), "Mutation points purchase both repeatable effects");
            Check(TotalPoints(stages) == points, "Buying upgrades never grants stage points");
            wallet.RestoreAccount(CurrencyType.ResearchSpecimens, 0, 0);
            wallet.RestoreRemainder(CurrencyType.ResearchSpecimens, 0);
            var rewardEnemy = Spawn("Normal", new Vector3(100, 100));
            for (int i = 0; i < 10; i++)
                rewardEnemy.GetComponent<CReward>().Grant();
            Check(wallet.GetBalance(CurrencyType.ResearchSpecimens) == 11,
                "A +10% supply multiplier pays 11 points for ten base-1 rewards without rounding every kill away");
            ClearEnemies();

            foreach (var kind in new[] { TurretKind.Basic, TurretKind.Explosive, TurretKind.Chain, TurretKind.Slow })
            {
                var turret = build.GetComponent<CClone>().Create(build.Plan(build.PlanIndex(kind)).prefab, Vector3.zero, Quaternion.identity);
                turret.Initialize(station);
                turret.SetLevel(4);
                var target = Spawn("Heavy", new Vector3(2, 0));
                int health = target.CurrentHP;
                var extra = turret.GetComponent<CAdditionalProjectile>();
                Check(extra != null, "Shared additional-projectile component: " + kind);
                Time.timeScale = 1;
                double until = EditorApplication.timeSinceStartup + 2;
                while (extra.ShotsFired == 0 && EditorApplication.timeSinceStartup < until)
                    yield return null;
                turret.enabled = false;
                Check(extra.ShotsFired == 1 && extra.LastDamage == Mathf.RoundToInt(turret.Damage * .25f),
                    kind + " fires a real extra shot at 25% of its final damage");
                until = EditorApplication.timeSinceStartup + 2;
                while (UnityEngine.Object.FindObjectsByType<TurretBullet>().Length > 0 && EditorApplication.timeSinceStartup < until)
                    yield return null;
                int expectedDamage = kind == TurretKind.Slow ? extra.LastDamage : turret.Damage + extra.LastDamage;
                Check(target.CurrentHP == health - expectedDamage, kind + " primary/extra projectile impacts apply the expected damage");
                Time.timeScale = 0;
                ClearEnemies();
                turret.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(turret.gameObject);
                yield return null;
            }

            Check(mutation.TryPurchase(mutation.Catalog[0]) && Math.Abs(mutation.AdditionalProjectileRatio - .5f) < .001f,
                "Repeating projectile mutation increases its damage ratio to 50%");
            Check(inventory.ImportProgress("{\"version\":1,\"items\":[{\"id\":\"saved\",\"kind\":0,\"grade\":3,\"upgradeLevel\":2}]}"), "Prepare owned turret for planet persistence");
            int travelReward = stages.MutationReward;
            mutationBefore = wallet.GetBalance(CurrencyType.MutationPoints);
            int planet = stages.CurrentPlanet;
            stages.NextPlanet();
            stages.NextPlanet();
            while (!save.IsReady)
                yield return null;
            Freeze();
            Check(stages.CurrentPlanet == planet + 1 && wallet.GetBalance(CurrencyType.MutationPoints) == mutationBefore + travelReward,
                "Double-clicking planet travel pays exactly one level-based mutation reward");
            Check(stages.StageLevel == 1 && stages.StagePoints == 0 && run.RepeatLevels == 0 && wallet.GetBalance(CurrencyType.Iron) == 0,
                "Planet travel resets stage level, points, minerals and the three run upgrades");
            Check(mutation.RepeatLevels == 3 && inventory.Find("saved").Grade == 3 && inventory.Find("saved").UpgradeLevel == 1,
                "Planet travel preserves mutations and owned turret grades");
            Check(stages.MutationReward == 0, "Level 1 travel cannot be farmed for free mutation points");
            stages.AddStagePoints(473);
            Check(stages.StageLevel == 4 && stages.StagePoints == 23, "A large reward processes multiple level-ups without losing remainder");
            wallet.TryAdd(CurrencyType.Iron, 1000);
            foreach (var definition in run.Catalog)
                run.TryPurchase(definition);
            Check(build.TryDeploy("saved", FreePosition(build, 0), out var storedTurret), "Deploy an owned turret before saving");
            storedTurret.enabled = false;
            wallet.RestoreRemainder(CurrencyType.ResearchSpecimens, .6);
            Check(save.SaveNow(), "New stage and upgrade state is saved atomically");
            Check(hud.TryToggleAt(station.transform.position) && hud.IsOpen, "Base click opens the new five-upgrade UI");
            Canvas.ForceUpdateCanvases();
            int frame = Time.frameCount;
            while (Time.frameCount < frame + 3) yield return null;
            ScreenCapture.CaptureScreenshot(ProgressionTools.Output + "/run-upgrades.png");
            frame = Time.frameCount;
            while (Time.frameCount < frame + 3) yield return null;
            hud.GetComponentInChildren<ScrollRect>().verticalNormalizedPosition = 0;
            frame = Time.frameCount;
            while (Time.frameCount < frame + 3) yield return null;
            ScreenCapture.CaptureScreenshot(ProgressionTools.Output + "/mutation-upgrades.png");
            frame = Time.frameCount;
            while (Time.frameCount < frame + 3) yield return null;
            Next(2);
        }
    }
}
