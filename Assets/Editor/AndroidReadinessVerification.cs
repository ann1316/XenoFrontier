using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;

namespace SpartaPlanet.Editor
{
    /// <summary>Virtual touchscreen integration in Play Mode. Does not build an APK or test PC controls.</summary>
    [InitializeOnLoad]
    public static class AndroidReadinessVerification
    {
        private const string Key = "SpartaPlanet.AndroidAudit";
        private const string Output = "Logs/MobileInput";
        private static readonly Stack<IEnumerator> routines = new Stack<IEnumerator>();
        private static readonly List<TouchState> queuedTouches = new List<TouchState>();
        private static readonly List<string> checks = new List<string>();
        private static readonly List<string> errors = new List<string>();
        private static Touchscreen device;
        private static Mouse[] mice;
        private static InputSettings.EditorInputBehaviorInPlayMode previousEditorBehavior;
        private static InputSettings.BackgroundBehavior previousBackgroundBehavior;
        private static bool changedInputSettings;
        private static double deadline;

        [Serializable]
        private sealed class Result
        {
            public bool passed;
            public string error;
            public string[] checks;
            public string scope = "Windows Editor virtual touchscreen and touch UI events; PC controls and Android APK/device tests excluded.";
        }

        static AndroidReadinessVerification()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                checks.Clear();
                errors.Clear();
                deadline = EditorApplication.timeSinceStartup + 180;
                Application.logMessageReceived += Log;
                routines.Push(Run());
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                routines.Clear();
                RestoreInput();
                Application.logMessageReceived -= Log;
                SessionState.SetBool(Key, false);
                SessionState.SetBool("SpartaPlanet.Research.Test", false);
                SessionState.SetBool("SpartaPlanet.Save.Test", false);
                SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", false);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying
                && !EditorApplication.isCompiling && !EditorApplication.isUpdating && File.Exists("AndroidAudit.request"))
            {
                File.Delete("AndroidAudit.request");
                Begin();
            }
            if (routines.Count == 0 || !EditorApplication.isPlaying)
                return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new Exception("Touch verification timed out.");
                var routine = routines.Peek();
                if (!routine.MoveNext())
                    routines.Pop();
                else if (routine.Current is IEnumerator nested)
                    routines.Push(nested);
                if (routines.Count == 0)
                    Finish("");
            }
            catch (Exception error)
            {
                Finish(error.ToString());
            }
        }

        [MenuItem("Tools/SpartaPlanet/Verify Mobile Touch Input")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode
                || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Stop Play Mode and save scene edits first.");
            Directory.CreateDirectory(Output + "/PlayerSaveProtection");
            foreach (string suffix in new[] { "", ".bak" })
            {
                string path = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.json" + suffix);
                if (File.Exists(path))
                    File.Copy(path, Output + "/PlayerSaveProtection/" + Path.GetFileName(path), true);
            }
            SessionState.SetBool("SpartaPlanet.Research.Test", true);
            SessionState.SetBool("SpartaPlanet.Save.Test", true);
            SessionState.SetBool("SpartaPlanet.GameplayPolish.FlowTest", true);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool condition, string description)
        {
            if (!condition)
                throw new Exception(description);
            checks.Add(description);
        }
        private static IEnumerator Frames(int count = 3)
        {
            int end = Time.frameCount + count;
            while (Time.frameCount < end)
                yield return null;
        }
        private static IEnumerator Seconds(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
                yield return null;
        }
        private static void Send(int id, Vector2 position, UnityEngine.InputSystem.TouchPhase phase)
            => queuedTouches.Add(new TouchState { touchId = id, position = position, phase = phase });

        private static void FlushTouchInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic || device == null)
                return;
            foreach (var state in queuedTouches)
                InputSystem.QueueStateEvent(device, state);
            queuedTouches.Clear();
        }
        private static IEnumerator Tap(int id, Vector2 point)
        {
            Send(id, point, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(id, point, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
        }

        private static IEnumerator Run()
        {
            Application.runInBackground = true;
            yield return Frames();
            var save = Find<SaveManager>();
            Check(save && save.SavePath.Contains(".Verification."), "Uses isolated verification save");
            GameFlowManager.Instance.NewGame();
            while (!GameFlowManager.Instance.IsPlaying)
                yield return null;
            foreach (var beacon in Find<MapManager>().Beacons)
                beacon.enabled = false;
            Find<SpartaPlanet.Economy.ResourceCollector>().enabled = false;
            var inventory = Find<TurretInventoryManager>();
            inventory.ImportProgress("{\"version\":1,\"items\":[{\"id\":\"first\",\"kind\":0,\"grade\":1},{\"id\":\"second\",\"kind\":0,\"grade\":1}]}");
            var build = Find<TurretConstructionManager>();
            var input = build.GetComponent<CPointerInput>();
            var hud = Find<ArsenalHUD>();
            var camera = Camera.main;
            var control = camera.GetComponent<CameraController>();
            var station = Find<DefenseBase>();
            Vector2? point = null;
            for (float y = -5; y <= 5 && !point.HasValue; y += .5f)
                for (float x = -5; x <= 5 && !point.HasValue; x += .5f)
                    if (build.CanPlace(build.PlanIndex(TurretKind.Basic), new Vector2(x, y), out _))
                        point = new Vector2(x, y);
            Check(point.HasValue, "Map has a valid touch placement position");
            control.RestoreView(new Vector3(point.Value.x, point.Value.y, camera.transform.position.z), 3);
            var screen = (Vector2)camera.WorldToScreenPoint(point.Value);
            Check(!input.IsOverUI(screen), "Touch placement fixture is outside UI");

            mice = InputSystem.devices.OfType<Mouse>().ToArray();
            foreach (var mouse in mice)
                InputSystem.RemoveDevice(mouse);
            previousEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            changedInputSettings = true;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            device = InputSystem.AddDevice<Touchscreen>();
            InputSystem.onBeforeUpdate += FlushTouchInput;
            Check(Mouse.current == null, "No mouse device is present during world interaction tests");
            yield return Frames();

            hud.Toggle();
            hud.ClickItem("first");
            Check(build.IsBuilding && !hud.IsOpen, "Selecting inventory item begins placement and closes inventory");
            Send(1, screen, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Check(input.Read().IsTouch && input.Read().Held, "EnhancedTouch detects a held virtual finger");
            Check(!inventory.Find("first").IsDeployed, "Touch down previews without deploying");
            Send(1, screen, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            Check(inventory.Find("first").IsDeployed, "Releasing finger deploys the turret");
            yield return Tap(2, screen);
            Check(!build.Selected, "Tapping selected turret toggles selection off");
            yield return Tap(3, screen);
            Check(build.Selected == inventory.Find("first").Deployed, "Finger tap selects a world turret");
            build.Cancel();

            Vector3 before = camera.transform.position;
            Vector2 dragEnd = screen + Vector2.right * 130;
            Send(4, screen, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(4, dragEnd, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return Frames();
            Send(4, dragEnd, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            Check(Vector3.Distance(before, camera.transform.position) > .05f, "One finger drag moves camera");
            Check(!build.Selected && !build.ResearchOpen, "Camera drag does not select a turret or base");

            screen = new Vector2(Screen.width * .5f, Screen.height * .5f);
            float size = camera.orthographicSize;
            Send(5, screen - Vector2.right * 50, UnityEngine.InputSystem.TouchPhase.Began);
            Send(6, screen + Vector2.right * 50, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(5, screen - Vector2.right * 100, UnityEngine.InputSystem.TouchPhase.Moved);
            Send(6, screen + Vector2.right * 100, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return Frames();
            Check(camera.orthographicSize < size, "Spreading two fingers zooms in");
            Send(5, screen - Vector2.right * 100, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            before = camera.transform.position;
            Send(6, screen, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return Frames();
            Send(6, screen, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            Check(Vector3.Distance(before, camera.transform.position) < .001f && !build.Selected,
                "Remaining pinch finger cannot turn into a drag or selection");

            control.RestoreView(new Vector3(point.Value.x, point.Value.y, camera.transform.position.z), 3);
            screen = camera.WorldToScreenPoint(point.Value);
            Vector2 ui = new Vector2(Screen.width * .05f, Screen.height * .95f);
            Check(input.IsOverUI(ui), "UI-origin fixture hits the resource HUD");
            before = camera.transform.position;
            Send(7, ui, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(7, screen, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return Frames();
            Send(7, screen, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            Check(Vector3.Distance(before, camera.transform.position) < .001f && !build.Selected,
                "A touch beginning over UI cannot pan or select in the world");

            build.BeginPlacement("second");
            yield return Tap(8, screen);
            Check(!inventory.Find("second").IsDeployed && build.IsBuilding, "Occupied ground rejects touch placement");
            hud.Toggle();
            Check(!build.IsBuilding && hud.IsOpen, "Inventory button cancels placement without losing the turret");
            hud.Close();
            Vector2? secondPoint = null;
            for (float y = -5; y <= 5 && !secondPoint.HasValue; y += .5f)
                for (float x = -5; x <= 5 && !secondPoint.HasValue; x += .5f)
                    if (build.CanPlace(build.PlanIndex(TurretKind.Basic), new Vector2(x, y), out _))
                        secondPoint = new Vector2(x, y);
            Check(secondPoint.HasValue, "Cancellation fixture uses genuinely buildable ground");
            control.RestoreView(new Vector3(secondPoint.Value.x, secondPoint.Value.y, camera.transform.position.z), 3);
            screen = camera.WorldToScreenPoint(secondPoint.Value);
            Check(!input.IsOverUI(screen), "Cancellation fixture is outside UI");
            build.BeginPlacement("second");
            Send(9, screen, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(9, screen, UnityEngine.InputSystem.TouchPhase.Canceled);
            yield return Frames();
            Check(!inventory.Find("second").IsDeployed, "Canceled touch never deploys a turret");
            Send(11, screen, UnityEngine.InputSystem.TouchPhase.Began);
            Send(12, screen + Vector2.right * 70, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(11, screen, UnityEngine.InputSystem.TouchPhase.Ended);
            Send(12, screen + Vector2.right * 70, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            Check(!inventory.Find("second").IsDeployed && build.IsBuilding,
                "Two fingers released over valid ground do not deploy");
            Send(13, screen + Vector2.up * 45, UnityEngine.InputSystem.TouchPhase.Began);
            yield return Frames();
            Send(13, screen, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return Frames();
            Check(!inventory.Find("second").IsDeployed, "Dragging placement preview waits for finger release");
            Send(13, screen, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return Frames();
            Check(inventory.Find("second").IsDeployed, "A fresh single-finger drag and release deploys after a pinch");
            Check(inventory.TryRecall("second"), "Recall second touch-deployed turret");
            build.Cancel();

            control.RestoreView(new Vector3(0, 0, camera.transform.position.z), 3);
            yield return Tap(10, camera.WorldToScreenPoint(station.transform.position));
            Check(build.ResearchOpen, "Touching the base opens upgrades");
            build.Cancel();

            Check(inventory.TryRecall("first"), "Recall touch-deployed turret before inventory fixture");
            inventory.ImportProgress("{\"version\":1,\"items\":[{\"id\":\"merge-a\",\"kind\":0,\"grade\":1},{\"id\":\"merge-b\",\"kind\":0,\"grade\":1}]}");
            hud.Toggle();
            yield return Frames();
            var source = hud.Slots.First(s => s.ItemId == "merge-a").GetComponent<CUIItemPointer>();
            var target = hud.Slots.First(s => s.ItemId == "merge-b").GetComponent<CUIItemPointer>();
            var data = new ExtendedPointerEventData(EventSystem.current)
            {
                device = device, pointerType = UIPointerType.Touch, pointerId = 100,
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, source.transform.position)
            };
            source.OnPointerDown(data);
            yield return Seconds(.6f);
            Check(hud.TooltipVisible, "Touch hold displays inventory tooltip");
            source.OnPointerUp(data);
            source.OnPointerClick(data);
            Check(!build.IsBuilding, "Releasing a long press does not begin placement");
            source.OnPointerDown(data);
            source.OnBeginDrag(data);
            Check(hud.IsDragging && build.InventoryDragging, "Touch drag shows the held inventory item");
            var secondFinger = new ExtendedPointerEventData(EventSystem.current)
            {
                device = device, pointerType = UIPointerType.Touch, pointerId = 101,
                button = PointerEventData.InputButton.Left, position = data.position
            };
            target.OnPointerDown(secondFinger);
            target.OnBeginDrag(secondFinger);
            source.OnPointerUp(data);
            target.OnDrop(data);
            source.OnEndDrag(data);
            source.OnPointerClick(data);
            Check(inventory.Count == 1 && inventory.Items[0].Grade == 2, "Touch drag merges matching turrets; second finger cannot steal drag");
            Check(!hud.IsDragging && !build.IsBuilding, "Touch drop clears drag state without starting placement");
            Check(errors.Count == 0, "No runtime script exceptions during touch tests");
            foreach (string suffix in new[] { "", ".bak" })
            {
                string path = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.json" + suffix);
                string backup = Output + "/PlayerSaveProtection/" + Path.GetFileName(path);
                if (File.Exists(backup))
                    Check(File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(backup)), "Player save unchanged: " + suffix);
            }
        }

        private static void Log(string message, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error) && stack.Contains("Assets/Script"))
                errors.Add(message);
        }

        private static void RestoreInput()
        {
            InputSystem.onBeforeUpdate -= FlushTouchInput;
            queuedTouches.Clear();
            if (device != null && device.added)
                InputSystem.RemoveDevice(device);
            device = null;
            if (mice != null)
                foreach (var mouse in mice)
                    if (!mouse.added)
                        InputSystem.AddDevice(mouse);
            mice = null;
            if (changedInputSettings)
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorBehavior;
                InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
            }
            changedInputSettings = false;
        }

        private static void Finish(string error)
        {
            routines.Clear();
            RestoreInput();
            Application.logMessageReceived -= Log;
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/verification.json", JsonUtility.ToJson(new Result
            {
                passed = string.IsNullOrEmpty(error), error = error, checks = checks.ToArray()
            }, true));
            EditorApplication.isPlaying = false;
        }
    }
}
