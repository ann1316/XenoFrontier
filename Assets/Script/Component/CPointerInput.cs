using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>One input snapshot shared by world selection and camera gestures.</summary>
[DisallowMultipleComponent]
public sealed class CPointerInput : MonoBehaviour
{
    public struct PointerFrame
    {
        public Vector2 Position, SecondPosition;
        public int TouchCount, FirstId, SecondId;
        public bool HasPointer, IsTouch, Pressed, Held, Released, Cancelled;
        public bool Blocked, Dragged, MultiTouch, CancelPressed;
        public float Scroll;
        public bool Tap => Released && !Cancelled && !Blocked && !Dragged && !MultiTouch;
    }

    [SerializeField, Min(1f)] private float touchDragThreshold = 16f;
    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private PointerEventData pointerEvent;
    private EventSystem eventSystem;
    private PointerFrame frame;
    private int sampledFrame = -1;
    private int trackedTouchId;
    private bool trackingTouch, touchBlocked, touchDragged, hadMultipleTouches;
    private Vector2 touchStart, touchPosition;
    private float lastTouchTime = float.NegativeInfinity;

    public bool UsesTouch => Application.isMobilePlatform || Time.unscaledTime - lastTouchTime < 1f;

    private void OnEnable() => EnhancedTouchSupport.Enable();

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
        hits.Clear();
        pointerEvent = null;
        eventSystem = null;
        trackingTouch = false;
        sampledFrame = -1;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            SuppressTouchGesture();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SuppressTouchGesture();
    }

    public void SuppressTouchGesture()
    {
        touchBlocked = true;
        frame.Blocked = true;
    }

    public PointerFrame Read()
    {
        if (sampledFrame == Time.frameCount)
            return frame;
        sampledFrame = Time.frameCount;
        frame = default;
        frame.CancelPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (Touch.activeTouches.Count > 0 || trackingTouch)
        {
            ReadTouches();
            return frame;
        }
        // Ignore a synthesized mouse click immediately following a finger release.
        if (Time.unscaledTime - lastTouchTime < .25f)
        {
            frame.IsTouch = true;
            return frame;
        }
        ReadMouse();
        return frame;
    }

    private void ReadTouches()
    {
        frame.IsTouch = true;
        lastTouchTime = Time.unscaledTime;
        Touch? primary = null;
        Touch? first = null;
        Touch? second = null;
        var touches = Touch.activeTouches;
        for (int i = 0; i < touches.Count; i++)
        {
            var touch = touches[i];
            if (trackingTouch && touch.touchId == trackedTouchId)
                primary = touch;
            if (!touch.inProgress)
                continue;
            if (!first.HasValue)
                first = touch;
            else if (!second.HasValue)
                second = touch;
            frame.TouchCount++;
            if (touch.began && IsOverUI(touch.screenPosition))
                touchBlocked = true;
        }

        if (!trackingTouch && first.HasValue)
        {
            primary = first;
            trackingTouch = true;
            trackedTouchId = first.Value.touchId;
            touchStart = first.Value.startScreenPosition;
            touchPosition = first.Value.screenPosition;
            touchBlocked = !first.Value.began || IsOverUI(touchStart);
            touchDragged = false;
            hadMultipleTouches = false;
            frame.Pressed = true;
        }
        if (!trackingTouch)
            return;

        if (primary.HasValue)
            touchPosition = primary.Value.screenPosition;
        float threshold = touchDragThreshold * Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 720f);
        touchDragged |= Vector2.Distance(touchStart, touchPosition) >= threshold;
        hadMultipleTouches |= frame.TouchCount > 1;
        frame.HasPointer = true;
        frame.Position = touchPosition;
        frame.Held = primary.HasValue && primary.Value.inProgress;
        frame.Released = !frame.Held;
        frame.Cancelled = !primary.HasValue || primary.Value.phase == UnityEngine.InputSystem.TouchPhase.Canceled;
        frame.Blocked = touchBlocked;
        frame.Dragged = touchDragged;
        frame.MultiTouch = hadMultipleTouches;
        if (second.HasValue)
        {
            frame.Position = first.Value.screenPosition;
            frame.SecondPosition = second.Value.screenPosition;
            frame.FirstId = first.Value.touchId;
            frame.SecondId = second.Value.touchId;
            if (IsOverUI(frame.Position) || IsOverUI(frame.SecondPosition))
            {
                touchBlocked = true;
                frame.Blocked = true;
            }
        }
        if (frame.TouchCount == 0)
            trackingTouch = false;
    }

    private void ReadMouse()
    {
        var mouse = Mouse.current;
        if (mouse == null)
            return;
        frame.HasPointer = true;
        frame.Position = mouse.position.ReadValue();
        frame.Pressed = mouse.leftButton.wasPressedThisFrame;
        frame.Held = mouse.leftButton.isPressed;
        frame.Released = mouse.leftButton.wasReleasedThisFrame;
        frame.CancelPressed |= mouse.rightButton.wasPressedThisFrame;
        frame.Scroll = mouse.scroll.ReadValue().y;
        if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange
            && (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer))
            frame.Scroll /= 120f;
    }

    public static bool IsTouchEvent(PointerEventData data)
        => data is ExtendedPointerEventData extended && extended.pointerType == UIPointerType.Touch;

    public bool IsOverUI(Vector2 screen)
    {
        if (!EventSystem.current)
            return false;
        hits.Clear();
        if (eventSystem != EventSystem.current || pointerEvent == null)
        {
            eventSystem = EventSystem.current;
            pointerEvent = new PointerEventData(eventSystem);
        }
        pointerEvent.Reset();
        pointerEvent.position = screen;
        eventSystem.RaycastAll(pointerEvent, hits);
        bool overUI = hits.Count > 0;
        hits.Clear();
        return overUI;
    }

    public bool IsInsideView(Camera camera, Vector2 screen) => camera && camera.pixelRect.Contains(screen);

    public Vector3 GroundPoint(Camera camera, Vector2 screen)
    {
        var ray = camera.ScreenPointToRay(screen);
        return new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float distance) ? ray.GetPoint(distance) : Vector3.zero;
    }
}
