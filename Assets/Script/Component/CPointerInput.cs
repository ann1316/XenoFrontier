using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Shared pointer/UI hit testing for construction and camera gestures.</summary>
[DisallowMultipleComponent]
public sealed class CPointerInput : MonoBehaviour
{
    private readonly List<RaycastResult> hits=new List<RaycastResult>();
    public bool IsOverUI(Vector2 screen)
    {
        if(!EventSystem.current)return false;
        hits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=screen},hits);
        return hits.Count>0;
    }
    public bool IsInsideView(Camera camera,Vector2 screen)=>camera && camera.pixelRect.Contains(screen);
    public Vector3 GroundPoint(Camera camera,Vector2 screen)
    {
        var ray=camera.ScreenPointToRay(screen);
        return new Plane(Vector3.forward,Vector3.zero).Raycast(ray,out float distance)?ray.GetPoint(distance):Vector3.zero;
    }
}
