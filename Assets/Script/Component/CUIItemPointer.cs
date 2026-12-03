using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Shared click, touch-hold and drag handling for inventory items.</summary>
[DisallowMultipleComponent]
public sealed class CUIItemPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
    IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [SerializeField, Min(.1f)] private float longPressSeconds = .45f;
    public event Action<PointerEventData> Clicked, Entered, Exited, Moved, LongPressed;
    public event Action<PointerEventData> DragStarted, Dragged, DragEnded, Dropped;
    private static CUIItemPointer activeOwner;
    private bool dragged, pressed, longPressed, clickEligible;
    private int pointerId;
    private float pressedAt;
    private Vector2 pressPosition;
    private PointerEventData heldEvent;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOwner() => activeOwner = null;

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || (activeOwner && activeOwner != this) || pressed)
            return;
        activeOwner = this;
        pointerId = data.pointerId;
        dragged = false;
        longPressed = false;
        clickEligible = true;
        pressed = true;
        heldEvent = data;
        pressPosition = data.position;
        pressedAt = Time.unscaledTime;
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (data.pointerId != pointerId || !pressed)
            return;
        pressed = false;
        heldEvent = null;
        if (CPointerInput.IsTouchEvent(data))
            Exited?.Invoke(data);
        if (!dragged && activeOwner == this)
            activeOwner = null;
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && data.pointerId == pointerId
            && clickEligible && !dragged && !longPressed)
        {
            clickEligible = false;
            Clicked?.Invoke(data);
        }
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (!CPointerInput.IsTouchEvent(data))
            Entered?.Invoke(data);
    }

    public void OnPointerExit(PointerEventData data) => Exited?.Invoke(data);

    public void OnPointerMove(PointerEventData data)
    {
        if (!CPointerInput.IsTouchEvent(data))
            Moved?.Invoke(data);
    }

    private void Update()
    {
        if (!pressed || dragged || longPressed || heldEvent == null || !CPointerInput.IsTouchEvent(heldEvent))
            return;
        float threshold = 16f * Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 720f);
        if (Vector2.Distance(pressPosition, heldEvent.position) > threshold)
        {
            heldEvent = null;
            return;
        }
        if (Time.unscaledTime - pressedAt < longPressSeconds)
            return;
        longPressed = true;
        LongPressed?.Invoke(heldEvent);
    }

    public void OnBeginDrag(PointerEventData data)
    {
        if (activeOwner != this || data.pointerId != pointerId || data.button != PointerEventData.InputButton.Left)
            return;
        dragged = true;
        clickEligible = false;
        DragStarted?.Invoke(data);
    }

    public void OnDrag(PointerEventData data)
    {
        if (dragged && activeOwner == this && data.pointerId == pointerId)
            Dragged?.Invoke(data);
    }

    public void OnEndDrag(PointerEventData data)
    {
        if (!dragged || data.pointerId != pointerId)
            return;
        ResetInteraction();
    }

    public void OnDrop(PointerEventData data)
    {
        if (activeOwner && activeOwner.dragged && activeOwner.pointerId == data.pointerId)
            Dropped?.Invoke(data);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            ResetInteraction();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            ResetInteraction();
    }

    private void OnDisable() => ResetInteraction();

    private void ResetInteraction()
    {
        bool wasDragging = dragged;
        dragged = false;
        pressed = false;
        clickEligible = false;
        heldEvent = null;
        if (activeOwner == this)
            activeOwner = null;
        if (wasDragging)
            DragEnded?.Invoke(null);
        Exited?.Invoke(null);
    }
}
