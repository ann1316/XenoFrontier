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

namespace SpartaPlanet.Editor
{
    /// <summary>Regression runner. Gameplay saves use the existing isolated test key.</summary>
    [InitializeOnLoad]
    public static class InheritanceVerification
    {
        private const string Key = "SpartaPlanet.InheritanceBatch";
        private const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/Inheritance";
        private static IEnumerator routine;
        private static readonly List<string> checks = new List<string>();

        static InheritanceVerification()
        {
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.update += Tick;
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Use a separate batch Editor; this runner reloads the saved scene.");

            StartVerification();
        }

        [MenuItem("Tools/SpartaPlanet/Verify Combat Inheritance")]
        public static void RunEditor()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save your scene edits before verification; no edits were discarded.");
            StartVerification();
        }

        private static void StartVerification()
        {
            if (ProgressionTools.WarnLegacyVerification()) return;
            Directory.CreateDirectory(Output);
            foreach (string file in new[] { "result.json", "combat.json", "pool.json", "research.json" })
                if (File.Exists(Output + "/" + file)) File.Delete(Output + "/" + file);
            SessionState.SetBool(Key, true);
            SessionState.SetInt(Key + ".Suite", 0);
            SessionState.SetFloat(Key + ".Started", (float)EditorApplication.timeSinceStartup);
            SessionState.SetBool(ResearchTools.TestKey, true);
            PlayerPrefs.DeleteKey("SpartaPlanet.Research.v1.Verification");
            try
            {
                ValidateAssets();
                OpenSceneAndPlay();
            }
            catch (Exception exception) { Abort(exception); }
        }

        private static void OpenSceneAndPlay()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayState(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false))
                return;

            int suite = SessionState.GetInt(Key + ".Suite", 0);
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                if (suite == 0) routine = RunCombat();
                else if (suite == 1) PoolVerification.Begin();
            }
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += Advance;
        }

        private static void Advance()
        {
            if (!SessionState.GetBool(Key, false)) return;
            try
            {
                int suite = SessionState.GetInt(Key + ".Suite", 0);
                if (suite == 0)
                {
                    RequirePassed(Output + "/combat.json");
                    SessionState.SetInt(Key + ".Suite", 1);
                    SessionState.SetBool(ResearchTools.TestKey, true);
                    OpenSceneAndPlay();
                }
                else if (suite == 1)
                {
                    RequirePassed(StageTools.Output + "/pool-verification.json");
                    File.Copy(StageTools.Output + "/pool-verification.json", Output + "/pool.json", true);
                    SessionState.SetInt(Key + ".Suite", 2);
                    EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
                    ResearchTools.Verify();
                }
                else if (SessionState.GetInt(ResearchTools.PhaseKey, 0) == 0)
                {
                    RequirePassed(ResearchTools.Output + "/research-verification.json");
                    File.Copy(ResearchTools.Output + "/research-verification.json", Output + "/research.json", true);
                    File.WriteAllText(Output + "/result.json", JsonUtility.ToJson(new Result { passed = true, checks = new[] { "Asset types and references", "Combat inheritance", "Pool regression", "Research/build/UI/save regression" } }, true));
                    SessionState.SetBool(Key, false);
                    if (Application.isBatchMode) EditorApplication.Exit(0);
                    else Debug.Log("Combat inheritance and regression checks passed.");
                }
            }
            catch (Exception exception) { Abort(exception); }
        }

        private static void Tick()
        {
            if (!EditorApplication.isCompiling && !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode
                && File.Exists("Inheritance.request"))
            {
                File.Delete("Inheritance.request");
                try { RunEditor(); }
                catch (Exception exception) { Abort(exception); }
            }
            if (!SessionState.GetBool(Key, false)) return;
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".Started", 0) > 300)
                    throw new TimeoutException("Inheritance regression timed out.");
                if (routine != null && !routine.MoveNext())
                {
                    routine = null;
                    File.WriteAllText(Output + "/combat.json", JsonUtility.ToJson(new Result { passed = true, checks = checks.ToArray() }, true));
                    EditorApplication.isPlaying = false;
                }
            }
            catch (Exception exception) { Abort(exception); }
        }

        private static void Abort(Exception exception)
        {
            routine = null;
            SessionState.SetBool(Key, false);
            SessionState.SetInt(ResearchTools.PhaseKey, 0);
            File.WriteAllText(Output + "/result.json", JsonUtility.ToJson(new Result { passed = false, error = exception.ToString(), checks = checks.ToArray() }, true));
            Debug.LogException(exception);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }

        private static void RequirePassed(string path)
        {
            var result = JsonUtility.FromJson<Result>(File.ReadAllText(path));
            Check(result.passed, path + ": " + result.error);
        }

        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }

        private static void ValidateAssets()
        {
            Check(typeof(Monster).IsAbstract && typeof(BaseTurret).IsAbstract && typeof(TurretBullet).IsAbstract,
                "Common contracts must be abstract.");
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                    Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "Missing script: " + path);
            }
            var splitter = AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Splitter"));
            Check(splitter is SplitterMonster, "Splitter prefab not migrated.");
            Check(new SerializedObject(splitter).FindProperty("fragmentPrefab").objectReferenceValue is MeleeMonster,
                "Fragment reference did not survive migration.");
            foreach (string name in new[] { "Normal", "Heavy", "Fragment" })
                Check(AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_" + name)).GetType() == typeof(MeleeMonster), "Melee type: " + name);
            foreach (var kind in new[] { TurretKind.Basic, TurretKind.Explosive, TurretKind.Chain })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BaseTurret>("Assets/Prefabs/Turret/Turret_" + kind + ".prefab");
                Check(prefab && prefab.Kind == kind, "Turret type: " + kind);
                var projectile = (TurretBullet)new SerializedObject(prefab).FindProperty("bulletPrefab").objectReferenceValue;
                Check(projectile && projectile.Kind == kind, "Projectile wiring: " + kind);
            }
            Check(AssetDatabase.LoadAssetAtPath<SlowTurret>("Assets/Prefabs/Turret/Turret_Slow.prefab"), "Slow turret type.");
            File.WriteAllText(Output + "/assets.txt", "Concrete prefab types, inherited fields, projectile references and missing-script checks passed.");
        }

        private static Monster Spawn(CClone clone, string name, Vector3 position, DefenseBase target = null)
        {
            var monster = clone.Create(AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_" + name)), position, Quaternion.identity);
            monster.Initialize(target);
            var drop = new SerializedObject(monster.GetComponent<CWeaponDrop>());
            drop.FindProperty("chance").floatValue = 0;
            drop.ApplyModifiedPropertiesWithoutUndo();
            return monster;
        }

        private static void ClearCombat()
        {
            foreach (var bullet in UnityEngine.Object.FindObjectsByType<TurretBullet>()) CPooledObject.Release(bullet.gameObject);
            foreach (var monster in Monster.Active.ToArray()) CPooledObject.Release(monster.gameObject);
        }

        private static IEnumerator RunCombat()
        {
            var stage = UnityEngine.Object.FindAnyObjectByType<StageManager>();
            while (!stage.Ready) yield return null;
            foreach (var beacon in stage.Map.Beacons) beacon.enabled = false;
            foreach (var collector in UnityEngine.Object.FindObjectsByType<ResourceCollector>()) collector.enabled = false;
            var station = UnityEngine.Object.FindAnyObjectByType<DefenseBase>();
            var starter = station.GetComponentInChildren<BaseTurret>();
            starter.enabled = false;
            Check(starter is BasicTurret && starter.IsBaseTurret, "Starter reference/type lost.");
            var clone = PoolManager.Instance.GetComponent<CClone>();
            ClearCombat();
            Vector3 origin = station.transform.position;

            var normal = Spawn(clone, "Normal", origin + Vector3.up * 3f);
            Check(normal.CurrentHP == 30 && normal.MoveSpeed == 1.5f, "Normal stats changed.");
            int shots = starter.ShotsFired;
            starter.enabled = true;
            float deadline = Time.time + 3f;
            while (!normal.IsDead && Time.time < deadline) yield return null;
            starter.enabled = false;
            Check(normal.IsDead && starter.ShotsFired - shots == 3, "Expected three real 10-damage shots.");
            ClearCombat();
            checks.Add("Starter uses SingleTargetBullet; normal dies after exactly three shots.");

            normal = Spawn(clone, "Normal", origin + Vector3.up * 2f, station);
            int hp = station.CurrentHP;
            deadline = Time.time + 2f;
            while (station.CurrentHP == hp && Time.time < deadline) yield return null;
            Check(station.CurrentHP == hp - 5, "Inherited melee movement/attack did not damage base.");
            Check(Vector2.Distance(normal.transform.position, origin) >= 1.44f, "Attack boundary overshot.");
            ClearCombat();
            station.RestoreHealth();
            checks.Add("Inherited CTransform movement reaches attack boundary and melee attack deals 5 damage.");

            var splitter = Spawn(clone, "Splitter", origin + Vector3.up * 4f, station);
            splitter.ConfigureRoute(new[] { (Vector2)(origin + Vector3.up * 2f), (Vector2)origin }, 3);
            splitter.TakeDamage(10000);
            var fragments = Monster.Active.ToArray();
            Check(fragments.Length == 2 && fragments.All(x => x.GetType() == typeof(MeleeMonster) && x.IsFragment && x.TargetBase == station && x.MaxHP == 20 && !x.Path.Complete), "Split child type/stats/route lost.");
            foreach (var fragment in fragments) fragment.TakeDamage(10000);
            Check(Monster.Active.Count == 0, "Fragments split recursively.");
            checks.Add("Splitter death hook creates exactly two melee fragments with inherited route/difficulty, without recursion.");

            foreach (var kind in new[] { TurretKind.Basic, TurretKind.Explosive, TurretKind.Chain })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BaseTurret>("Assets/Prefabs/Turret/Turret_" + kind + ".prefab");
                var turret = clone.Create(prefab, origin, Quaternion.identity);
                turret.Initialize(station);
                var a = Spawn(clone, "Heavy", origin + Vector3.up * 2f);
                var b = Spawn(clone, "Heavy", origin + Vector3.up * 2.5f);
                var c = Spawn(clone, "Heavy", origin + Vector3.up * 3f);
                Check(a.CurrentHP == 100 && a.MoveSpeed == 0.65f, "Heavy stats changed.");
                deadline = Time.time + 1f;
                while (turret.ShotsFired == 0 && Time.time < deadline) yield return null;
                turret.enabled = false;
                deadline = Time.time + 1f;
                while (UnityEngine.Object.FindObjectsByType<TurretBullet>().Length > 0 && Time.time < deadline) yield return null;
                if (kind == TurretKind.Basic) Check(a.CurrentHP == 90 && b.CurrentHP == 100 && c.CurrentHP == 100, "Single-target damage.");
                if (kind == TurretKind.Explosive) Check(a.CurrentHP == 85 && b.CurrentHP == 85 && c.CurrentHP == 85, "Explosion damage.");
                if (kind == TurretKind.Chain) Check(a.CurrentHP == 90 && b.CurrentHP == 88 && c.CurrentHP == 85, "Chain bounce damage/visited tracking.");
                if (kind == TurretKind.Chain)
                {
                    // Keep the same monster generations to detect a visited-set left over from the prior lease.
                    a.ConfigureRoute(null, 1);
                    b.ConfigureRoute(null, 1);
                    c.ConfigureRoute(null, 1);
                    var reused = clone.Create(CombatEditorTypes.BulletPrefab(kind), a.transform.position, Quaternion.identity);
                    reused.Launch(a, 10, 20f, station);
                    reused.Configure(kind, 0f, 3f, 3, 1.2f, 0);
                    deadline = Time.time + 1f;
                    while (reused.isActiveAndEnabled && Time.time < deadline) yield return null;
                    Check(!reused.isActiveAndEnabled && a.CurrentHP == 90 && b.CurrentHP == 88 && c.CurrentHP == 85,
                        "Reused chain projectile retained its visited set or damage multiplier.");
                }
                UnityEngine.Object.Destroy(turret.gameObject);
                ClearCombat();
                yield return null;
            }
            checks.Add("Real constructed-prefab shots preserve single-target, explosive AOE and 10/12/15 chain damage; reused chain resets visited targets and damage.");
        }

        [Serializable]
        private sealed class Result
        {
            public bool passed;
            public string error;
            public string[] checks;
        }
    }
}
