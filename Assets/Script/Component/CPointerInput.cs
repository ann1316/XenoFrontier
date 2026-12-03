using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Shared pointer/UI hit testing for construction and camera gestures.</summary>
[DisallowMultipleComponent]
public sealed class CPointerInput : MonoBehaviour
{
    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private PointerEventData pointerEvent;
    private EventSystem eventSystem;
    private void OnDisable()
    {
        hits.Clear();
        pointerEvent = null;
        eventSystem = null;
    }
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
