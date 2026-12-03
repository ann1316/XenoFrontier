using SpartaPlanet.Combat;
using UnityEngine;


/// <summary>Orthographic camera gestures; all scene selection runs in Update before this LateUpdate.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Camera))]
public sealed class CameraController : MonoBehaviour
{
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField] private CPointerInput pointer;
    [SerializeField] private SpriteRenderer terrain;
    [SerializeField, Min(.1f)] private float minimumSize = 2f;
    [SerializeField, Min(.1f)] private float maximumSize = 15f;
    [SerializeField, Range(.02f, .5f)] private float zoomSensitivity = .15f;
    [SerializeField, Min(0)] private float dragThreshold = 6f;
    [SerializeField] private SpartaPlanet.World.MapManager map; private Camera view;
    private bool tracking, dragging;
    private Vector2 pressPoint, previousPoint;
    private float pinchDistance;
    private int pinchFirstId, pinchSecondId;
    public bool IsDragging => dragging;
    public float MinimumSize => minimumSize;
    public float MaximumSize => maximumSize;
    public void RestoreView(Vector3 position, float size)
    {
        if (!view)
            view = GetComponent<Camera>();
        ResetGesture();
        transform.position = position;
        view.orthographicSize = Mathf.Clamp(size, minimumSize, maximumSize);
        ClampToTerrain();
    }
    private void Awake() => view = GetComponent<Camera>();
    private void OnDisable() => ResetGesture();
    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            ResetGesture();
    }
    private void OnValidate()
    {
        minimumSize = Mathf.Max(.1f, minimumSize);
        maximumSize = Mathf.Max(minimumSize, maximumSize);
    }
    private void ResetGesture()
    {
        tracking = false;
        dragging = false;
        pinchDistance = 0;
    }
    private void LateUpdate()
    {
        if (!pointer)
        {
            ResetGesture();
            return;
        }
        var input = pointer.Read();
        if (!input.HasPointer)
        {
            ResetGesture();
            return;
        }
        if (input.IsTouch)
        {
            ProcessTouch(input);
            return;
        }
        ProcessPointer(input.Position, input.Scroll, input.Pressed, input.Held, input.Released);
    }

    private void ProcessTouch(CPointerInput.PointerFrame input)
    {
        if (!construction || !construction.CanAct || input.Blocked || input.Cancelled
            || construction.IsBuilding || construction.InventoryDragging || construction.Selected || construction.ResearchOpen)
        {
            ResetGesture();
            return;
        }
        if (input.TouchCount >= 2)
        {
            tracking = false;
            dragging = false;
            if (!pointer.IsInsideView(view, input.Position) || !pointer.IsInsideView(view, input.SecondPosition))
            {
                pinchDistance = 0;
                return;
            }
            float distance = Vector2.Distance(input.Position, input.SecondPosition);
            if (pinchDistance > 1f && distance > 1f && pinchFirstId == input.FirstId && pinchSecondId == input.SecondId)
            {
                float steps = Mathf.Log(distance / pinchDistance) / zoomSensitivity;
                ZoomAt((input.Position + input.SecondPosition) * .5f, steps);
            }
            pinchDistance = distance;
            pinchFirstId = input.FirstId;
            pinchSecondId = input.SecondId;
            return;
        }
        pinchDistance = 0;
        // Do not start a new drag or tap with the finger left behind by a pinch.
        if (input.MultiTouch)
        {
            ResetGesture();
            return;
        }
        if (input.Held && !input.Pressed && !input.Dragged)
            return;
        ProcessPointer(input.Position, 0, input.Pressed, input.Held, input.Released);
    }
    // Public entry point also permits deterministic gesture verification without synthetic OS input.
    public void ProcessPointer(Vector2 screen, float wheelSteps, bool pressed, bool held, bool released)
    {
        if (GameFlowManager.Instance && !GameFlowManager.Instance.IsPlaying)
        {
            ResetGesture();
            return;
        }
        if (!view)
            view = GetComponent<Camera>();
        if (!view.orthographic || !pointer || !construction)
        {
            ResetGesture();
            return;
        }
        if (construction.InventoryDragging)
        {
            ResetGesture();
            return;
        }
        if (!pointer.IsInsideView(view, screen) || pointer.IsOverUI(screen))
        {
            ResetGesture();
            return;
        }
        if (wheelSteps != 0)
        {
            ZoomAt(screen, wheelSteps);
            if (tracking)
                previousPoint = screen;
        }
        if (construction.IsBuilding || construction.InventoryDragging || construction.Selected || construction.ResearchOpen)
        {
            ResetGesture();
            return;
        }
        if (pressed)
        {
            tracking = true;
            dragging = false;
            pressPoint = previousPoint = screen;
        }
        if (released || !held)
        {
            ResetGesture();
            return;
        }
        if (!tracking)
            return;
        if (!dragging && Vector2.Distance(screen, pressPoint) < dragThreshold)
            return;
        dragging = true;
        // World-space cursor delta naturally accounts for resolution and current zoom.
        Vector3 delta = pointer.GroundPoint(view, previousPoint) - pointer.GroundPoint(view, screen);
        transform.position += new Vector3(delta.x, delta.y, 0);
        ClampToTerrain();
        previousPoint = screen;
    }
    public void ZoomAt(Vector2 screen, float steps)
    {
        if (!view)
            view = GetComponent<Camera>();
        if (!view.orthographic || !pointer)
            return;
        Vector3 before = pointer.GroundPoint(view, screen);
        float exponent = Mathf.Clamp(-steps * zoomSensitivity, -20, 20);
        view.orthographicSize = Mathf.Clamp(view.orthographicSize * Mathf.Exp(exponent), minimumSize, maximumSize);
        Vector3 after = pointer.GroundPoint(view, screen);
        transform.position += new Vector3(before.x - after.x, before.y - after.y, 0);
        ClampToTerrain();
    }
    public void ResetForMap(Bounds bounds)
    {
        if (!view)
            view = GetComponent<Camera>();
        ResetGesture();
        transform.position = new Vector3(bounds.center.x, bounds.center.y, transform.position.z);
        view.orthographicSize = Mathf.Clamp(bounds.extents.y + 1, minimumSize, maximumSize);
        ClampToTerrain();
    }
    private void ClampToTerrain()
    {
        if (!terrain)
            return;
        Bounds bounds = map && map.Layout != null ? map.MapBounds : terrain.bounds;
        float halfHeight = view.orthographicSize, halfWidth = halfHeight * view.aspect;
        Vector3 p = transform.position;
        p.x = bounds.size.x <= 2 * halfWidth ? bounds.center.x : Mathf.Clamp(p.x, bounds.min.x + halfWidth, bounds.max.x - halfWidth);
        p.y = bounds.size.y <= 2 * halfHeight ? bounds.center.y : Mathf.Clamp(p.y, bounds.min.y + halfHeight, bounds.max.y - halfHeight);
        transform.position = p;
    }
}
