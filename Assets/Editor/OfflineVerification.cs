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

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class OfflineVerification
    {
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();
        static OfflineVerification() => EditorApplication.update += Tick;

        public static void Begin()
        {
            checks.Clear();
            checks.AddRange(SessionState.GetString("SpartaPlanet.Offline.Checks", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
            deadline = EditorApplication.timeSinceStartup + 90;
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
                    throw new Exception("Offline verification timed out.");
                if (!routine.MoveNext())
                    routine = null;
            }
            catch (Exception error)
            {
                routine = null;
                Finish(false, error.ToString());
            }
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
            checks.Add(message);
        }
        private static SaveManager.Progress Copy(SaveManager.Progress data) => JsonUtility.FromJson<SaveManager.Progress>(JsonUtility.ToJson(data));
        private static SaveManager.Account Account(SaveManager.Progress data, CurrencyType type) => data.accounts.First(a => a.type == type);
        private static void Next(int phase)
        {
            SessionState.SetString("SpartaPlanet.Offline.Checks", string.Join("\n", checks));
            SessionState.SetInt(OfflineTools.PhaseKey, phase);
            EditorApplication.isPlaying = false;
        }

        private static void Finish(bool passed, string error = "")
        {
            Directory.CreateDirectory(OfflineTools.Output);
            File.WriteAllText(OfflineTools.Output + "/verification.json", JsonUtility.ToJson(new Result { passed = passed, error = error, checks = checks.ToArray() }, true));
            SessionState.SetInt(OfflineTools.PhaseKey, 0);
            SessionState.SetBool(OfflineTools.TestKey, false);
            SessionState.SetBool(SaveTools.TestKey, false);
            var hud = Find<OfflineProgressHUD>();
            if (hud) hud.Close();
            Time.timeScale = 1;
            EditorApplication.isPlaying = false;
        }
        [Serializable] private sealed class Result { public bool passed; public string error; public string[] checks; }
        [Serializable] private sealed class Envelope { public string payload; }
        private static SaveManager.Progress Read(string path)
            => JsonUtility.FromJson<SaveManager.Progress>(JsonUtility.FromJson<Envelope>(File.ReadAllText(path)).payload);

        private static IEnumerator Run()
        {
            var save = Find<SaveManager>();
            while (!save.IsReady)
                yield return null;
            Time.timeScale = 0;
            var offline = Find<OfflineProgressManager>();
            var stages = Find<StageManager>();
            var wallet = Find<CurrencyManager>();
            var build = Find<TurretConstructionManager>();
            var inventory = Find<TurretInventoryManager>();
            var collector = Find<ResourceCollector>();
            var station = Find<DefenseBase>();
            var starter = station.GetComponentInChildren<BaseTurret>();
            var hud = Find<OfflineProgressHUD>();
            int phase = SessionState.GetInt(OfflineTools.PhaseKey, 0);

            if (phase == 2)
            {
                Check(save.LoadedExisting && offline.LastResult != null, "Actual restart automatically settles the one-hour saved fixture");
                var receipt = offline.LastResult;
                Check(receipt.elapsedSeconds >= 3600 && receipt.endLevel > receipt.startLevel && receipt.minerals > 0 && receipt.researchSpecimens > 0,
                    "Restart awards minerals, research specimens and multiple stage levels");
                Check(receipt.reason == OfflineStopReason.DefenseLimit && receipt.progressedSeconds < receipt.acceptedSeconds,
                    "Actual restart stops at the combat-power defense limit");
                Check(stages.StageLevel == receipt.endLevel && wallet.GetBalance(CurrencyType.MutationPoints) == 0,
                    "Settled level is restored without granting mutation currency or travelling planets");
                Check(hud.IsOpen && Time.timeScale == 0, "Scene-authored receipt opens and pauses gameplay");
                var primary = Read(save.SavePath);
                var backup = Read(save.BackupPath);
                Check(primary.stageLevel == receipt.endLevel && backup.stageLevel == receipt.endLevel
                    && Account(primary, CurrencyType.Iron).balance == Account(backup, CurrencyType.Iron).balance
                    && (DateTime.UtcNow - DateTime.Parse(backup.savedUtc).ToUniversalTime()).TotalSeconds < 60,
                    "Primary and backup both contain the committed offline checkpoint before receipt interaction");
                string committed = File.ReadAllText(save.SavePath);
                Check(committed.Contains("offlinePointRemainder"), "Fractional offline stage progress is persisted");
                int frame = Time.frameCount;
                while (Time.frameCount < frame + 3) yield return null;
                ScreenCapture.CaptureScreenshot(OfflineTools.Output + "/offline-result.png");
                frame = Time.frameCount;
                while (Time.frameCount < frame + 3) yield return null;
                hud.Close();
                Time.timeScale = 0;
                SessionState.SetInt("SpartaPlanet.Offline.AfterMinerals", wallet.GetBalance(CurrencyType.Iron));
                SessionState.SetInt("SpartaPlanet.Offline.AfterLevel", stages.StageLevel);
                Check(save.SaveNow(), "Closing the receipt saves no second reward");
                Next(3);
                yield break;
            }

            if (phase == 3)
            {
                Check(save.RecoveredBackup, "A damaged primary recovers the already-settled backup");
                Check(offline.LastResult.acceptedSeconds < 60, "Second actual restart uses the new checkpoint, not the previous hour");
                Check(wallet.GetBalance(CurrencyType.Iron) == SessionState.GetInt("SpartaPlanet.Offline.AfterMinerals", -1)
                    && stages.StageLevel == SessionState.GetInt("SpartaPlanet.Offline.AfterLevel", -1),
                    "A restart at the defense limit cannot claim the same rewards again");
                Check(!hud.IsOpen, "Short immediate restarts do not interrupt play with an offline popup");
                Check(save.ResetAllProgress(), "Full reset remains available with offline progress installed");
                while (!save.IsReady) yield return null;
                Check(save.Capture().offlinePointRemainder == 0 && offline.LastResult == null,
                    "Full reset clears offline fractions and the last receipt");
                Next(4);
                yield break;
            }

            if (phase == 4)
            {
                Check(save.LoadedExisting && stages.CurrentPlanet == 1 && stages.StageLevel == 1,
                    "Restart after full reset retains a fresh planet and stage");
                Check(save.SavePath.Contains(".Verification."), "All restart and reset checks use isolated verification saves");
                Finish(true);
                yield break;
            }

            Check(starter.GetComponent<CCombatPower>() && build.PlanCount == 4, "Power component is connected to the base turret");
            double baseline = offline.CombatPower;
            Check(baseline > 0, "Base turret contributes initial combat power");
            starter.SetLevel(2);
            Check(Math.Abs(offline.CombatPower - baseline) < .001, "Retired individual turret level cannot inflate combat power");
            starter.SetLevel(1);
            double storedPower = offline.CombatPower;
            inventory.ImportProgress("{\"version\":1,\"items\":[{\"id\":\"reserve\",\"kind\":0,\"grade\":5,\"upgradeLevel\":20}]}");
            Check(Math.Abs(offline.CombatPower - storedPower) < .001, "Undeployed inventory turrets do not increase combat power");

            var clone = build.GetComponent<CClone>();
            double basic = 0;
            foreach (var kind in new[] { TurretKind.Basic, TurretKind.Explosive, TurretKind.Chain, TurretKind.Slow })
            {
                var turret = clone.Create(build.Plan(build.PlanIndex(kind)).prefab, Vector3.zero, Quaternion.identity);
                turret.Initialize(station);
                var component = turret.GetComponent<CCombatPower>();
                Check(component, kind + " prefab has the shared power component");
                double power = component.AttackPower(offline.Settings);
                if (kind == TurretKind.Basic) basic = power;
                if (kind == TurretKind.Explosive || kind == TurretKind.Chain)
                    Check(power > basic, kind + " power includes its multi-target effect");
                if (kind == TurretKind.Slow)
                    Check(power == 0 && component.SlowSupport(offline.Settings) > 0,
                        "Slow turret supplies capped support rather than fictitious direct DPS");
                UnityEngine.Object.Destroy(turret.gameObject);
                yield return null;
            }

            wallet.TryAdd(CurrencyType.MutationPoints, 20);
            var mutation = Find<PermanentUpgradeManager>();
            Check(mutation.TryPurchase(mutation.Catalog[0]), "Purchase mutation for power calculation");
            Check(offline.CombatPower > baseline && offline.CombatPower < baseline * 1.3,
                "Additional projectile contributes its rounded single-target damage");
            mutation.ResetAll();
            wallet.ResetAll();
            inventory.ClearProgress();

            var fixture = save.Capture();
            fixture.offline.combatPower = 120;
            fixture.savedUtc = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc).ToString("O");
            var start = DateTime.Parse(fixture.savedUtc).ToUniversalTime();
            int monsters = Monster.Active.Count;
            var hour = Copy(fixture);
            var result = OfflineProgressCalculator.Calculate(hour, start.AddHours(1), offline.Settings);
            Check(result.endLevel > result.startLevel && result.minerals > 0 && result.researchSpecimens > 0,
                "Pure calculation advances stages and both earned currencies");
            Check(Monster.Active.Count == monsters, "Offline calculation creates no monsters or projectiles");
            var halves = Copy(fixture);
            OfflineProgressCalculator.Calculate(halves, start.AddMinutes(30), offline.Settings);
            OfflineProgressCalculator.Calculate(halves, start.AddHours(1), offline.Settings);
            Check(hour.stageLevel == halves.stageLevel && hour.stagePoints == halves.stagePoints
                && Account(hour, CurrencyType.Iron).balance == Account(halves, CurrencyType.Iron).balance
                && Account(hour, CurrencyType.ResearchSpecimens).balance == Account(halves, CurrencyType.ResearchSpecimens).balance
                && Math.Abs(hour.offlinePointRemainder - halves.offlinePointRemainder) < .00001,
                "One hour and two half-hour settlements produce consistent rewards and fractional progress");
            var again = OfflineProgressCalculator.Calculate(hour, start.AddHours(1), offline.Settings);
            Check(again.minerals == 0 && again.researchSpecimens == 0 && again.acceptedSeconds == 0,
                "Identical checkpoint cannot be settled twice");
            var weak = Copy(fixture);
            weak.offline.combatPower = 0;
            result = OfflineProgressCalculator.Calculate(weak, start.AddHours(1), offline.Settings);
            Check(result.reason == OfflineStopReason.DefenseLimit && result.minerals == 0 && result.researchSpecimens == 0,
                "Below 50 percent required power stops both combat and mining");
            var dead = Copy(fixture);
            dead.baseHealth = 0;
            Check(OfflineProgressCalculator.Calculate(dead, start.AddHours(1), offline.Settings).reason == OfflineStopReason.BaseDestroyed,
                "Destroyed bases cannot gain offline rewards");
            var backwards = Copy(fixture);
            result = OfflineProgressCalculator.Calculate(backwards, start.AddHours(-1), offline.Settings);
            Check(result.reason == OfflineStopReason.ClockRollback && backwards.savedUtc == fixture.savedUtc && result.minerals == 0,
                "Backwards clock awards nothing and preserves the high-water checkpoint");
            var legacy = Copy(fixture);
            legacy.offline = null;
            Check(OfflineProgressCalculator.Calculate(legacy, start.AddHours(1), offline.Settings).reason == OfflineStopReason.LegacySave,
                "Legacy saves without a power snapshot establish a baseline without invented historical rewards");
            var cap = Copy(fixture);
            cap.offline.combatPower = 1e12;
            result = OfflineProgressCalculator.Calculate(cap, start.AddDays(2), offline.Settings);
            Check(result.capped && result.acceptedSeconds == 8 * 3600, "Long absences are limited to the configured eight hours");
            var invalid = Copy(fixture);
            invalid.savedUtc = "invalid";
            Check(OfflineProgressCalculator.Calculate(invalid, start, offline.Settings).reason == OfflineStopReason.InvalidClock,
                "Invalid timestamps establish a safe checkpoint without rewards");
            var boosted = Copy(fixture);
            boosted.offline.researchSpecimensPerKill *= 2;
            var original = OfflineProgressCalculator.Calculate(Copy(fixture), start.AddMinutes(5), offline.Settings);
            result = OfflineProgressCalculator.Calculate(boosted, start.AddMinutes(5), offline.Settings);
            Check(result.endLevel == original.endLevel && Math.Abs(result.researchSpecimens - original.researchSpecimens * 2) <= 1,
                "Supply mutation affects payout without multiplying combat power or stage points");
            var fasterMining = Copy(fixture);
            fasterMining.offline.mineralsPerSecond *= 2;
            result = OfflineProgressCalculator.Calculate(fasterMining, start.AddMinutes(1), offline.Settings);
            original = OfflineProgressCalculator.Calculate(Copy(fixture), start.AddMinutes(1), offline.Settings);
            Check(result.minerals > original.minerals, "Mining speed upgrades increase offline production");
            Check(OfflineProgressSettings.Efficiency(.49) == 0 && OfflineProgressSettings.Efficiency(.5) == .25
                && OfflineProgressSettings.Efficiency(1) == 1 && OfflineProgressSettings.Efficiency(20) == 2,
                "Power efficiency curve has the configured floor, normal rate and 200 percent ceiling");

            var run = Find<RunUpgradeManager>();
            wallet.TryAdd(CurrencyType.Iron, 100000);
            for (int i = 0; i < 30; i++)
                Check(run.TryPurchase(run.Catalog[0]), "Purchase a current global damage upgrade for restart fixture");
            collector.enabled = true;
            Check(save.SaveNow() && save.Capture().offline.combatPower > baseline, "Save records current deployed power and production profile");
            Next(2);
        }
    }
}
