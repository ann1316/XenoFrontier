using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Reusable inventory pointer events. A drag never also becomes a click.</summary>
[DisallowMultipleComponent]
public sealed class CUIItemPointer : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
    IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public event Action<PointerEventData> Clicked, Entered, Exited, Moved, DragStarted, Dragged, DragEnded, Dropped;
    private bool dragged;
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left)
            dragged = false;
    }
    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && !dragged)
            Clicked?.Invoke(data);
    }
    public void OnPointerEnter(PointerEventData data) => Entered?.Invoke(data);
    public void OnPointerExit(PointerEventData data) => Exited?.Invoke(data);
    public void OnPointerMove(PointerEventData data) => Moved?.Invoke(data);
    public void OnBeginDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left)
            return;
        dragged = true;
        DragStarted?.Invoke(data);
    }
    public void OnDrag(PointerEventData data)
    {
        if (dragged)
            Dragged?.Invoke(data);
    }
    public void OnEndDrag(PointerEventData data)
    {
        if (dragged)
            DragEnded?.Invoke(data);
    }
    public void OnDrop(PointerEventData data) => Dropped?.Invoke(data);
    private void OnDisable()
    {
        if (dragged)
            DragEnded?.Invoke(null);
        dragged = false;
    }
}
