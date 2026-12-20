using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 土俵のギミックパネルに置くピザ。
/// クリック・ドラッグの操作を受けて、DohyouGimmickUI に伝える（処理は DohyouGimmickUI 側で行う）。
/// </summary>
public class DohyouPizza : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private DohyouGimmickUI owner;
    private bool isDragging = false;

    /// <summary>
    /// 操作を伝える先を設定する
    /// </summary>
    public void Setup(DohyouGimmickUI owner)
    {
        this.owner = owner;
    }

    /// <summary>
    /// クリック：回す（ドラッグしたあとは回さない）
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (isDragging || eventData.dragging) return;
        if (owner != null) owner.OnClickPizza();
    }

    /// <summary>
    /// ドラッグ開始
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        isDragging = true;
        if (owner != null) owner.OnBeginDragPizza(eventData);
    }

    /// <summary>
    /// ドラッグ中
    /// </summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnDragPizza(eventData);
    }

    /// <summary>
    /// ドラッグ終了：土俵の位置と角度が合っていればハマる
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        isDragging = false;
        if (owner != null) owner.OnEndDragPizza(eventData);
    }
}
