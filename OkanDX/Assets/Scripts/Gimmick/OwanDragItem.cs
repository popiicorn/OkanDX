using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// ドラッグで動かすお椀。
/// ドラッグの操作を受けて、OwanArrangeGimmick に伝える（処理は OwanArrangeGimmick 側で行う）。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class OwanDragItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private OwanArrangeGimmick owner;

    /// <summary>
    /// 操作を伝える先を設定する
    /// </summary>
    public void Setup(OwanArrangeGimmick owner)
    {
        this.owner = owner;
    }

    /// <summary>
    /// ドラッグ開始
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnBeginDragOwan(this, eventData);
    }

    /// <summary>
    /// ドラッグ中
    /// </summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnDragOwan(this, eventData);
    }

    /// <summary>
    /// ドラッグ終了
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnEndDragOwan(this);
    }
}
