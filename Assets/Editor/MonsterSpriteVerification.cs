using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    /// <summary>Runs real Play Mode combat in an empty scene, without player saves or progression managers.</summary>
    [InitializeOnLoad]
    public static class MonsterSpriteVerification
    {
        private const string PendingKey = "SpartaPlanet.MonsterSprites.Verify";
        private const string SceneKey = "SpartaPlanet.MonsterSprites.SceneSetup";
        private static IEnumerator routine;
        private static double started;
        private static readonly List<string> checks = new List<string>();

        [Serializable]
        private sealed class SceneBackup { public SceneSetup[] scenes; }

        [Serializable]
        private sealed class Result { public bool passed; public string error; public string[] checks; }

        static MonsterSpriteVerification()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Tools/SpartaPlanet/Verify Monster Sprite Art")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before verification.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (scene.isDirty)
                    throw new InvalidOperationException("Save your scene changes before verification; no scene edits were discarded.");
            }

            SessionState.SetString(SceneKey, JsonUtility.ToJson(new SceneBackup { scenes = EditorSceneManager.GetSceneManagerSetup() }));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(PendingKey, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                checks.Clear();
                started = EditorApplication.timeSinceStartup;
                routine = Run();
                EditorApplication.update += Tick;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(PendingKey, false);
                EditorApplication.update -= Tick;
                var backup = JsonUtility.FromJson<SceneBackup>(SessionState.GetString(SceneKey, "{}"));
                if (backup.scenes != null && backup.scenes.Length > 0 && backup.scenes.All(scene => !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(backup.scenes);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(PendingKey + ".Passed", false) ? 0 : 1);
            }
        }

        private static void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying)
                    throw new Exception("Play Mode was interrupted.");
                if (EditorApplication.timeSinceStartup - started > 90)
                    throw new Exception("Sprite verification timed out.");
                if (!routine.MoveNext())
                    Finish(true, "");
            }
            catch (Exception error)
            {
                Finish(false, error.ToString());
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
            checks.Add(message);
        }

        private static IEnumerator Run()
        {
            Application.runInBackground = true;
            Check(!SaveManager.Instance, "Verification scene has no player save manager.");
            var wallet = new GameObject("Verification Wallet").AddComponent<CurrencyManager>();
            var pool = new GameObject("Verification Pool").AddComponent<PoolManager>();
            CClone clone = pool.GetComponent<CClone>();
            var station = new GameObject("Verification Base").AddComponent<DefenseBase>();

            foreach (string kind in new[] { "Normal", "Heavy" })
            {
                Monster prefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_" + kind + ".prefab");
                var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Monster_" + kind + ".png").OfType<Sprite>().ToArray();
                Check(sprites.Length == 18, kind + ": 18 imported sprites.");
                Check(sprites.All(sprite => sprite.rect.width == 320 && sprite.rect.height == 320), kind + ": 320px cells.");
                Monster monster = clone.Create(prefab, Vector3.right * 4f, Quaternion.identity);
                monster.Initialize(station);
                CSpriteAnimation animation = monster.GetComponent<CSpriteAnimation>();
                Check(animation && animation.HasDeath, kind + ": renderer and death frames connected.");
                Check(animation.Animator && animation.Animator.runtimeAnimatorController && animation.Animator.cullingMode == AnimatorCullingMode.AlwaysAnimate,
                    kind + ": editable Animator controller is connected and offscreen death playback is enabled.");
                Check(monster.BaseMaxHP == (kind == "Normal" ? 30 : 100), kind + ": original HP retained.");
                Check(Mathf.Approximately(monster.MoveSpeed, kind == "Normal" ? 1.5f : 0.65f), kind + ": original movement speed retained.");
                Check(!monster.transform.Find("Outline").gameObject.activeSelf, kind + ": old circle outline hidden.");
                var seen = new HashSet<Sprite>();
                float deadline = Time.time + 0.65f;
                while (Time.time < deadline)
                {
                    seen.Add(animation.Renderer.sprite);
                    yield return null;
                }
                Check(monster.transform.position.x < 3.9f, kind + ": moves through CTransform in Play Mode.");
                Check(animation.CurrentMotion == CSpriteAnimation.Motion.Move && seen.Count >= 3, kind + ": walking frames advance.");
                Check(animation.Renderer.flipX, kind + ": faces left toward the base.");

                monster.GetComponent<Rigidbody2D>().position = Vector2.left * 4f;
                monster.transform.position = Vector3.left * 4f;
                deadline = Time.time + 0.1f;
                while (Time.time < deadline)
                    yield return null;
                Check(!animation.Renderer.flipX, kind + ": faces right after changing route direction.");

                monster.GetComponent<Rigidbody2D>().position = Vector2.right;
                monster.transform.position = Vector3.right;
                monster.Initialize(station);
                int previousHealth = station.CurrentHP;
                bool sawAttack = false;
                deadline = Time.time + 1.5f;
                while (station.CurrentHP == previousHealth && Time.time < deadline)
                {
                    sawAttack |= animation.CurrentMotion == CSpriteAnimation.Motion.Attack;
                    yield return null;
                }
                Check(sawAttack && station.CurrentHP == previousHealth - monster.AttackDamage, kind + ": attack animation accompanies one original damage tick.");
                Check(animation.Renderer.sprite.name.StartsWith("Attack_"), kind + ": damage happens during attack frames.");

                int balance = wallet.GetBalance(CurrencyType.SupplyPoints);
                int hits = 0;
                while (!monster.IsDead && hits < 20)
                {
                    monster.TakeDamage(10);
                    hits++;
                }
                Check(hits == (kind == "Normal" ? 3 : 10), kind + ": expected number of 10-damage hits kills monster.");
                Check(monster.gameObject.activeSelf && animation.CurrentMotion == CSpriteAnimation.Motion.Death, kind + ": death plays before pool return.");
                Check(!Monster.Active.Contains(monster) && !monster.GetComponent<Rigidbody2D>().simulated, kind + ": corpse is excluded from combat and physics.");
                Check(!monster.transform.Find("HealthBar").gameObject.activeSelf, kind + ": health bar hidden on death.");
                monster.TakeDamage(100);
                monster.ApplyStageLevel(2);
                Check(monster.CurrentHP == 0 && wallet.GetBalance(CurrencyType.SupplyPoints) == balance + monster.GetComponent<CReward>().Amount,
                    kind + ": repeated damage and level updates cannot revive or reward corpse twice.");
                previousHealth = station.CurrentHP;
                deadline = Time.time + animation.DeathDuration + 0.5f;
                seen.Clear();
                while (monster.gameObject.activeSelf && Time.time < deadline)
                {
                    seen.Add(animation.Renderer.sprite);
                    yield return null;
                }
                Check(!monster.gameObject.activeSelf && seen.Count >= 5, kind + ": death frames finish and return to pool.");
                Check(station.CurrentHP == previousHealth, kind + ": dying monster stops attacking.");

                int version = monster.SpawnVersion;
                Monster reused = clone.Create(prefab, Vector3.right * 4f, Quaternion.identity);
                reused.Initialize(station);
                Check(reused == monster && reused.SpawnVersion > version && !reused.IsDead && reused.CurrentHP == reused.MaxHP,
                    kind + ": same pooled instance respawns with full health.");
                Check(reused.GetComponent<Rigidbody2D>().simulated && reused.transform.Find("HealthBar").gameObject.activeSelf,
                    kind + ": physics and health bar restored on reuse.");
                reused.TakeDamage(int.MaxValue);
                CPooledObject.Release(reused.gameObject);
                reused = clone.Create(prefab, Vector3.right * 5f, Quaternion.identity);
                reused.Initialize(null);
                deadline = Time.time + animation.DeathDuration + 0.3f;
                while (Time.time < deadline)
                    yield return null;
                Check(reused.gameObject.activeSelf && !reused.IsDead && animation.Renderer.sprite.name == "Move_01",
                    kind + ": interrupted death leaves no delayed callback in next pool lease.");
                CPooledObject.Release(reused.gameObject);
            }

            Monster splitterPrefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_Splitter.prefab");
            Monster splitter = clone.Create(splitterPrefab, Vector3.up * 4f, Quaternion.identity);
            splitter.Initialize(station);
            splitter.TakeDamage(int.MaxValue);
            Check(!splitter.gameObject.activeSelf && Monster.Active.Count == 2, "Unchanged splitter still returns immediately and spawns two fragments.");
            foreach (Monster fragment in Monster.Active.ToArray())
                CPooledObject.Release(fragment.gameObject);
            Check(pool.ActiveCount == 0 && Monster.Active.Count == 0, "Combat cleanup leaves no active monsters or leased objects.");
        }

        private static void Finish(bool success, string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(PendingKey + ".Passed", success);
            Directory.CreateDirectory(MonsterSpriteTools.Output);
            File.WriteAllText(Path.Combine(MonsterSpriteTools.Output, "verification.json"),
                JsonUtility.ToJson(new Result { passed = success, error = error, checks = checks.ToArray() }, true));
            EditorApplication.isPlaying = false;
        }
    }
}
