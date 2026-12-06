using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CaptionResizeHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public CaptionPanelInteraction target;
    private int? pointer;
    private float startScale;
    private Vector2 startPoint;
    private RectTransform parent;

    public void OnBeginDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || pointer.HasValue || target == null) return;
        parent = target.transform.parent as RectTransform;
        if (!CaptionPanelInteraction.TryPressLocalPoint(parent, data, out startPoint)) return;
        pointer = data.pointerId;
        startScale = target.CurrentScale;
    }

    public void OnDrag(PointerEventData data)
    {
        if (pointer != data.pointerId || !CaptionPanelInteraction.TryLocalPoint(parent, data, out Vector2 point)) return;
        float width = ((RectTransform)target.transform).rect.width;
        target.SetScale(startScale + (point.x - startPoint.x - point.y + startPoint.y) / width);
    }

    public void OnEndDrag(PointerEventData data) { if (pointer == data.pointerId) pointer = null; }
    void OnDisable() { pointer = null; }
}
