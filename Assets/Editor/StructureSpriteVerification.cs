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
    public static class StructureSpriteVerification
    {
        private const string PendingKey = "SpartaPlanet.StructureSprites.Verify";
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks = new List<string>();

        static StructureSpriteVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
                {
                    checks.Clear();
                    deadline = EditorApplication.timeSinceStartup + 90;
                    routine = Run();
                }
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    routine = null;
                    SessionState.SetBool(PendingKey, false);
                }
            };
        }

        [MenuItem("Tools/SpartaPlanet/Verify Structure Sprite Art")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Stop Play Mode and save scene changes before testing.");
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
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Structure test timeout.");
                if (!routine.MoveNext()) Finish(true, "");
            }
            catch (Exception error) { Finish(false, error.ToString()); }
        }

        private static void Finish(bool passed, string error)
        {
            routine = null;
            Directory.CreateDirectory(StructureSpriteTools.Output);
            File.WriteAllText(Path.Combine(StructureSpriteTools.Output, "verification.json"), JsonUtility.ToJson(new Result { passed = passed, error = error, checks = checks.ToArray() }, true));
            EditorApplication.isPlaying = false;
        }

        [Serializable] private sealed class Result { public bool passed; public string error; public string[] checks; }
        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool success, string message)
        {
            if (!success) throw new Exception(message);
            checks.Add(message);
        }
        private static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }
        private static IEnumerator Capture(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(StructureSpriteTools.Output, name + ".png"));
            double until = EditorApplication.timeSinceStartup + 0.6;
            while (EditorApplication.timeSinceStartup < until) yield return null;
        }

        private static IEnumerator Run()
        {
            var stage = Find<StageManager>();
            while (!stage.Ready) yield return null;
            Check(!SaveManager.Instance, "Actual player save is excluded");
            foreach (var beacon in UnityEngine.Object.FindObjectsByType<MonsterBeacon>()) beacon.enabled = false;
            foreach (var enemy in Monster.Active.ToArray()) CPooledObject.Release(enemy.gameObject);
            foreach (var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>()) turret.enabled = false;
            Find<ResourceCollector>().enabled = false;
            Find<RunUpgradeManager>().ResetAll();
            Find<PermanentUpgradeManager>().ResetAll();
            var station = Find<DefenseBase>();
            station.RestoreHealth();
            var clone = Find<PoolManager>().GetComponent<CClone>();
            var heavyPrefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_Heavy.prefab");
            var baseAnimation = station.GetComponent<CSpriteAnimation>();
            Check(baseAnimation && station.GetComponent<CStructureVisual>().IsReady, "Scene base uses shared animation and structure component");
            var baseTurret = UnityEngine.Object.FindObjectsByType<BaseTurret>().First(t => t.IsBaseTurret);
            Check(baseTurret.GetComponent<CStructureVisual>().IsReady, "Attached base turret uses new art");
            foreach (string kind in new[] { "Base", "Basic", "Explosive", "Chain", "Slow" })
            {
                var frames = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Structure_" + kind + ".png").OfType<Sprite>().ToArray();
                Check(frames.Length == 8, kind + ": four idle and four action sprites imported");
            }
            var timer = Wait(0.3f);
            while (timer.MoveNext()) yield return null;
            station.TakeDamage(42);
            yield return null;
            yield return null;
            Check(station.CurrentHP == 958 && baseAnimation.CurrentMotion == CSpriteAnimation.Motion.Attack, "Base hit reaction accompanies exact original HP loss");
            timer = Wait(0.5f);
            while (timer.MoveNext()) yield return null;
            Check(baseAnimation.CurrentMotion == CSpriteAnimation.Motion.Idle, "Base returns to idle after hit reaction");

            foreach (string kind in new[] { "Basic", "Explosive", "Chain", "Slow" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BaseTurret>("Assets/Prefabs/Turret/Turret_" + kind + ".prefab");
                var turret = clone.Create(prefab, station.transform.position + Vector3.right * 4, Quaternion.identity);
                turret.Initialize(station);
                var visual = turret.GetComponent<CStructureVisual>();
                var animation = turret.GetComponent<CSpriteAnimation>();
                var origin = turret.transform.position;
                var scale = turret.transform.localScale;
                Check(visual && visual.IsReady && animation, kind + ": runtime CClone instance has art references");
                Check(animation.Animator && animation.Animator.runtimeAnimatorController && animation.Animator.cullingMode == AnimatorCullingMode.AlwaysAnimate,
                    kind + ": real Animator controller remains active offscreen");
                Check(turret.Damage == prefab.Damage && Mathf.Approximately(turret.EffectiveInterval, prefab.EffectiveInterval), kind + ": original combat stats retained");
                var seen = new HashSet<Sprite>();
                float until = Time.time + 0.8f;
                while (Time.time < until)
                {
                    seen.Add(animation.Renderer.sprite);
                    yield return null;
                }
                Check(seen.Count >= 3, kind + ": idle loop advances without enemies");
                var monster = clone.Create(heavyPrefab, origin + Vector3.left * 2.2f, Quaternion.identity);
                monster.Initialize(null);
                until = Time.time + 0.9f;
                if (kind == "Slow")
                {
                    while (monster.GetComponent<CSlowEffect>().Multiplier >= 1 && Time.time < until) yield return null;
                    Check(monster.GetComponent<CSlowEffect>().Multiplier < 1 && animation.CurrentMotion == CSpriteAnimation.Motion.Attack, "Slow aura pulse matches real slowing effect");
                    Check(turret.ShotsFired == 0 && monster.CurrentHP == monster.MaxHP, "Slow visual does not add damage or projectiles");
                }
                else
                {
                    while (turret.ShotsFired == 0 && Time.time < until) yield return null;
                    Check(turret.ShotsFired == 1 && animation.CurrentMotion == CSpriteAnimation.Motion.Attack, kind + ": action begins on actual projectile creation");
                    Check(animation.Renderer.sprite.name == "Action_01", kind + ": muzzle discharge starts on first action frame");
                    Check(animation.Animator.GetCurrentAnimatorStateInfo(0).IsName("Attack"), kind + ": Animator is in Attack state");
                    Check(!animation.Renderer.flipX, kind + ": left-facing target keeps source orientation");
                    int hp = monster.CurrentHP;
                    until = Time.time + 0.4f;
                    while (monster.CurrentHP == hp && Time.time < until) yield return null;
                    Check(monster.CurrentHP < hp, kind + ": projectile still damages target");
                    monster.transform.position = origin + Vector3.right * 2.2f;
                    monster.GetComponent<Rigidbody2D>().position = monster.transform.position;
                    yield return null;
                    yield return null;
                    if (kind != "Chain")
                        Check(animation.Renderer.flipX && visual.MuzzlePosition.x > origin.x, kind + ": right-facing art and muzzle mirror together");
                }
                Check(turret.transform.position == origin && turret.transform.localScale == scale && turret.transform.rotation == Quaternion.identity,
                    kind + ": visual motion preserves root position, scale and rotation");
                turret.enabled = false;
                yield return null;
                yield return null;
                Check(!animation.enabled && animation.CurrentMotion == CSpriteAnimation.Motion.Idle, kind + ": disabled turret stops visual playback");
                turret.enabled = true;
                yield return null;
                Check(animation.enabled, kind + ": re-enabled turret resumes playback");
                CPooledObject.Release(monster.gameObject);
                turret.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(turret.gameObject);
                foreach (var bullet in UnityEngine.Object.FindObjectsByType<TurretBullet>()) CPooledObject.Release(bullet.gameObject);
                yield return null;
            }

            station.TakeDamage(int.MaxValue);
            yield return null;
            yield return null;
            Check(!baseAnimation.enabled, "Destroyed base stops idle animation");
            station.RestoreHealth();
            yield return null;
            Check(baseAnimation.enabled && baseAnimation.Renderer.color == Color.white, "Restored base resumes normal art");
            var camera = Camera.main;
            camera.transform.position = station.transform.position + new Vector3(0, 1, -10);
            camera.orthographicSize = 5;
            int index = 0;
            foreach (string kind in new[] { "Basic", "Explosive", "Chain", "Slow" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BaseTurret>("Assets/Prefabs/Turret/Turret_" + kind + ".prefab");
                var turret = clone.Create(prefab, station.transform.position + new Vector3((index % 2 == 0 ? -1 : 1) * 3, index / 2 * 2.5f - 0.3f, 0), Quaternion.identity);
                turret.Initialize(station);
                index++;
            }
            baseTurret.enabled = true;
            yield return null;
            var capture = Capture("structures-idle");
            while (capture.MoveNext()) yield return null;
            foreach (var visual in UnityEngine.Object.FindObjectsByType<CStructureVisual>()) visual.Animation.PlayAction(0.8f);
            station.TakeDamage(25);
            capture = Capture("structures-action");
            while (capture.MoveNext()) yield return null;
            Check(Monster.Active.Count == 0, "Temporary test monsters cleaned up");
        }
    }
}
