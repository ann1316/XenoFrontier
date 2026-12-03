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
                if (EditorApplication.timeSinceStartup - started > 150)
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

        private static IEnumerator VerifyBeacon(CClone clone, DefenseBase station)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<MonsterBeacon>("Assets/Prefabs/StageBeacon.prefab");
            var beacon = clone.Create(prefab, new Vector3(8, 0, 0), Quaternion.identity);
            beacon.Configure(station, null, 1, 1, 0);
            var animation = beacon.GetComponent<CSpriteAnimation>();
            var visual = beacon.GetComponent<CStructureVisual>();
            Vector3 origin = beacon.transform.position;
            Vector3 scale = beacon.transform.localScale;
            Check(animation && visual && visual.IsReady, "Burrow beacon reuses shared Animator components");
            Check(!animation.Animator.applyRootMotion, "Beacon root motion disabled");
            var seen = new HashSet<Sprite>();
            float until = Time.time + 1.1f;
            while (Time.time < until)
            {
                seen.Add(animation.Renderer.sprite);
                yield return null;
            }
            Check(seen.Count >= 3, "Beacon breathing advances through multiple sprites");
            var monster = beacon.SpawnNext();
            Check(monster && animation.CurrentMotion == CSpriteAnimation.Motion.Attack,
                "Successful monster spawn starts the beacon action");
            Check(Vector3.Distance(monster.transform.position, origin) < 0.01f,
                "Monster spawn stays at original beacon position");
            monster.Initialize(null);
            yield return null;
            Time.timeScale = 0f;
            float pausedTime = animation.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            double pauseUntil = EditorApplication.timeSinceStartup + 0.2;
            while (EditorApplication.timeSinceStartup < pauseUntil)
                yield return null;
            Check(Mathf.Abs(animation.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime - pausedTime) < 0.001f,
                "Beacon animation respects game pause");
            Time.timeScale = 1f;
            seen.Clear();
            until = Time.time + 0.9f;
            while (Time.time < until)
            {
                seen.Add(animation.Renderer.sprite);
                yield return null;
            }
            Check(seen.Count >= 3 && animation.CurrentMotion == CSpriteAnimation.Motion.Idle,
                "Spawn reaction advances and returns to breathing");
            Check(beacon.transform.position == origin && beacon.transform.localScale == scale,
                "Beacon animation never moves or scales the spawn root");
            CPooledObject.Release(monster.gameObject);
            visual.enabled = false;
            animation.ResetPlayback();
            monster = beacon.SpawnNext();
            Check(monster && animation.CurrentMotion == CSpriteAnimation.Motion.Idle,
                "Disabled visual unsubscribes from spawn events");
            CPooledObject.Release(monster.gameObject);
            visual.enabled = true;
            monster = beacon.SpawnNext();
            Check(monster && animation.CurrentMotion == CSpriteAnimation.Motion.Attack,
                "Re-enabled visual reconnects spawn events");
            CPooledObject.Release(monster.gameObject);
            UnityEngine.Object.Destroy(beacon.gameObject);
            yield return null;
        }

        private static IEnumerator Run()
        {
            Application.runInBackground = true;
            Check(!SaveManager.Instance, "Verification scene has no player save manager.");
            var wallet = new GameObject("Verification Wallet").AddComponent<CurrencyManager>();
            var pool = new GameObject("Verification Pool").AddComponent<PoolManager>();
            CClone clone = pool.GetComponent<CClone>();
            var station = new GameObject("Verification Base").AddComponent<DefenseBase>();

            var beaconCheck = VerifyBeacon(clone, station);
            while (beaconCheck.MoveNext())
                yield return beaconCheck.Current;

            foreach (string kind in new[] { "Normal", "Heavy", "Fragment", "Splitter" })
            {
                Monster prefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_" + kind + ".prefab");
                var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Monster_" + kind + ".png").OfType<Sprite>().ToArray();
                Check(sprites.Length == 18, kind + ": 18 imported sprites.");
                Check(sprites.All(sprite => sprite.rect.width > 0 && sprite.rect.height > 0), kind + ": registered sprite rectangles are valid.");
                Monster monster = clone.Create(prefab, Vector3.right * 4f, Quaternion.identity);
                monster.Initialize(station);
                CSpriteAnimation animation = monster.GetComponent<CSpriteAnimation>();
                Check(animation && animation.HasDeath, kind + ": renderer and death frames connected.");
                Check(animation.Animator && animation.Animator.runtimeAnimatorController && animation.Animator.cullingMode == AnimatorCullingMode.AlwaysAnimate,
                    kind + ": editable Animator controller is connected and offscreen death playback is enabled.");
                Check(monster.BaseMaxHP == prefab.BaseMaxHP, kind + ": prefab HP retained.");
                var prefabData = new SerializedObject(prefab);
                Check(Mathf.Approximately(monster.MoveSpeed, prefabData.FindProperty("moveSpeed").floatValue), kind + ": prefab movement speed retained.");
                VerifyRegistration(kind, sprites, animation);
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

                int balance = wallet.GetBalance(CurrencyType.ResearchSpecimens);
                // Isolate the per-monster death/reuse test; actual two-child splitting is checked below.
                if (kind == "Splitter")
                    monster.Initialize(null);
                int hits = 0;
                while (!monster.IsDead && hits < 20)
                {
                    monster.TakeDamage(10);
                    hits++;
                }
                Check(hits == Mathf.CeilToInt(monster.MaxHP / 10f), kind + ": expected number of 10-damage hits kills monster.");
                Check(monster.gameObject.activeSelf && animation.CurrentMotion == CSpriteAnimation.Motion.Death, kind + ": death plays before pool return.");
                Check(!Monster.Active.Contains(monster) && !monster.GetComponent<Rigidbody2D>().simulated, kind + ": corpse is excluded from combat and physics.");
                Check(!monster.transform.Find("HealthBar").gameObject.activeSelf, kind + ": health bar hidden on death.");
                monster.TakeDamage(100);
                monster.ApplyStageLevel(2);
                Check(monster.CurrentHP == 0 && wallet.GetBalance(CurrencyType.ResearchSpecimens) == balance + monster.GetComponent<CReward>().Amount,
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
                Check(reused.GetComponent<Rigidbody2D>().simulated && !reused.transform.Find("HealthBar").gameObject.activeSelf,
                    kind + ": physics restored and health bar hidden until damage on reuse.");
                if (kind == "Splitter")
                    reused.Initialize(null);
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
            Check(splitter.gameObject.activeSelf && splitter.IsDead && Monster.Active.Count == 2, "Splitter plays death while spawning exactly two live fragments.");
            Check(Monster.Active.All(m => m.IsFragment && m.GetComponent<CSpriteAnimation>() && m.GetComponent<Animator>()), "Both spawned fragments use their new Animator artwork.");
            int childCount = Monster.Active.Count;
            splitter.TakeDamage(int.MaxValue);
            Check(Monster.Active.Count == childCount, "Repeated damage cannot split the dead parent twice.");
            foreach (Monster fragment in Monster.Active.ToArray())
                CPooledObject.Release(fragment.gameObject);
            float splitDeadline = Time.time + splitter.GetComponent<CSpriteAnimation>().DeathDuration + 0.5f;
            while (splitter.gameObject.activeSelf && Time.time < splitDeadline)
                yield return null;
            Check(!splitter.gameObject.activeSelf, "Parent corpse returns to pool after death animation.");
            Check(pool.ActiveCount == 0 && Monster.Active.Count == 0, "Combat cleanup leaves no active monsters or leased objects.");
            var camera = new GameObject("Monster Artwork Preview Camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.orthographic = true;
            camera.orthographicSize = 2.3f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.09f, 0.13f);
            string[] kinds = { "Normal", "Heavy", "Splitter", "Fragment" };
            var gallery = new List<Monster>();
            var bodyOrigins = new List<Vector3>();
            var spritesSeen = new List<HashSet<Sprite>>();
            for (int i = 0; i < kinds.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<Monster>("Assets/Prefabs/Enemy/Monster_" + kinds[i] + ".prefab");
                var instance = clone.Create(prefab, new Vector3(-3f + i * 2f, 0f, 0f), Quaternion.identity);
                instance.Initialize(null);
                instance.enabled = false;
                instance.GetComponent<CSpriteAnimation>().SetLocomotion(Vector2.right, true);
                gallery.Add(instance);
                bodyOrigins.Add(instance.transform.Find("Body").localPosition);
                spritesSeen.Add(new HashSet<Sprite>());
            }
            float galleryDeadline = Time.time + 2.3f;
            while (Time.time < galleryDeadline)
            {
                for (int i = 0; i < gallery.Count; i++)
                {
                    var instance = gallery[i];
                    spritesSeen[i].Add(instance.GetComponent<CSpriteAnimation>().Renderer.sprite);
                    Check(Vector3.Distance(instance.transform.position, new Vector3(-3f + i * 2f, 0f, 0f)) < 0.0001f
                        && instance.transform.Find("Body").localPosition == bodyOrigins[i],
                        kinds[i] + ": Animator leaves root/body positions unchanged");
                }
                float nextSample = Time.time + 0.1f;
                while (Time.time < nextSample)
                    yield return null;
            }
            for (int i = 0; i < gallery.Count; i++)
                Check(spritesSeen[i].Count >= 4, kinds[i] + ": in-place walk cycles animate without transform drift");
            Directory.CreateDirectory(MonsterSpriteTools.Output);
            ScreenCapture.CaptureScreenshot(Path.Combine(MonsterSpriteTools.Output, "Registered-Monsters.png"));
            double captureDeadline = EditorApplication.timeSinceStartup + 0.8;
            while (EditorApplication.timeSinceStartup < captureDeadline)
                yield return null;
            foreach (var instance in gallery)
            {
                instance.enabled = true;
                CPooledObject.Release(instance.gameObject);
            }
        }

        [Serializable] private sealed class Registration { public Sheet[] sheets; }
        [Serializable] private sealed class Sheet { public string kind; public Frame[] frames; }
        [Serializable] private sealed class Frame { public string name; public Vector2 pivot; }

        private static void VerifyRegistration(string kind, Sprite[] sprites, CSpriteAnimation animation)
        {
            var data = JsonUtility.FromJson<Registration>(File.ReadAllText("Assets/Editor/MonsterFrameRegistration.json"));
            var sheet = data.sheets.Single(s => s.kind == kind);
            foreach (var frame in sheet.frames)
            {
                var sprite = sprites.Single(s => s.name == frame.name);
                Vector2 actual = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
                Check(Vector2.Distance(actual, frame.pivot) < 0.002f, kind + ": registered body/contact pivot " + frame.name);
            }
            Check(!animation.Animator.applyRootMotion, kind + ": root motion disabled");
            foreach (var clip in animation.Animator.runtimeAnimatorController.animationClips)
            {
                Check(!AnimationUtility.GetCurveBindings(clip).Any(b => b.type == typeof(Transform)),
                    kind + ": " + clip.name + " cannot shift root/body transforms");
            }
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
