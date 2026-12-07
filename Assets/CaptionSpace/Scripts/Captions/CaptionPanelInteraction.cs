using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

// The same pointer handlers accept desktop mouse events and XRI controller-ray events.
[RequireComponent(typeof(RectTransform))]
public sealed class CaptionPanelInteraction : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public float minimumScale = 0.5f;
    public float maximumScale = 2f;
    private RectTransform panel, parent;
    private Vector3 originalPosition, originalScale;
    private Vector2 startPointer;
    private Vector3 startPosition;
    private int? dragPointer;

    void Awake()
    {
        panel = (RectTransform)transform;
        parent = panel.parent as RectTransform;
        originalPosition = panel.localPosition;
        originalScale = panel.localScale;
    }

    public void OnBeginDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || dragPointer.HasValue ||
            !TryPressLocalPoint(parent, data, out startPointer)) return;
        dragPointer = data.pointerId;
        startPosition = panel.localPosition;
    }

    public void OnDrag(PointerEventData data)
    {
        if (dragPointer != data.pointerId || !TryLocalPoint(parent, data, out Vector2 point)) return;
        panel.localPosition = startPosition + (Vector3)(point - startPointer);
        KeepVisible();
    }

    public void OnEndDrag(PointerEventData data) { if (dragPointer == data.pointerId) dragPointer = null; }
    void OnDisable() { dragPointer = null; }

    public void IncreaseSize() => SetScale(CurrentScale + 0.1f);
    public void DecreaseSize() => SetScale(CurrentScale - 0.1f);
    public float CurrentScale => panel.localScale.x / originalScale.x;

    public void SetScale(float value)
    {
        panel.localScale = originalScale * Mathf.Clamp(value, minimumScale, maximumScale);
        KeepVisible();
    }

    public void ResetLayout()
    {
        dragPointer = null;
        panel.localPosition = originalPosition;
        panel.localScale = originalScale;
    }

    private void KeepVisible()
    {
        if (parent == null) return;
        Vector3 position = panel.localPosition;
        Vector2 half = Vector2.Scale(panel.rect.size, (Vector2)panel.localScale) * 0.5f;
        // The caption uses a centred pivot. Keep its handle reachable within the canvas.
        if (half.x * 2 < parent.rect.width)
            position.x = Mathf.Clamp(position.x, parent.rect.xMin + half.x, parent.rect.xMax - half.x);
        if (half.y * 2 < parent.rect.height)
            position.y = Mathf.Clamp(position.y, parent.rect.yMin + half.y, parent.rect.yMax - half.y);
        panel.localPosition = position;
    }

    public static bool TryLocalPoint(RectTransform planeTransform, PointerEventData data, out Vector2 point)
    {
        point = default;
        if (planeTransform == null) return false;
        if (data is TrackedDeviceEventData tracked && tracked.rayPoints != null)
        {
            // Use the controller ray directly, rather than screen coordinates that change with head movement.
            var plane = new Plane(planeTransform.forward, planeTransform.position);
            for (int i = 1; i < tracked.rayPoints.Count; i++)
            {
                Vector3 segment = tracked.rayPoints[i] - tracked.rayPoints[i - 1];
                var ray = new Ray(tracked.rayPoints[i - 1], segment);
                if (plane.Raycast(ray, out float distance) && distance <= segment.magnitude)
                {
                    point = planeTransform.InverseTransformPoint(ray.GetPoint(distance));
                    return true;
                }
            }
            return false;
        }
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(planeTransform, data.position, data.pressEventCamera, out point);
    }

    public static bool TryPressLocalPoint(RectTransform planeTransform, PointerEventData data, out Vector2 point)
    {
        point = default;
        if (planeTransform == null) return false;
        if (data is TrackedDeviceEventData)
        {
            if (data.pointerPressRaycast.gameObject == null) return TryLocalPoint(planeTransform, data, out point);
            point = planeTransform.InverseTransformPoint(data.pointerPressRaycast.worldPosition);
            return true;
        }
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(planeTransform, data.pressPosition, data.pressEventCamera, out point);
    }
}
