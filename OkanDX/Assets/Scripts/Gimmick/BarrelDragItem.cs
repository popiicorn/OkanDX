using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 樽のギミックパネルの床に置くアイテム。
/// クリック・ドラッグの操作を受けて、BarrelGimmickUI に伝える（処理は BarrelGimmickUI 側で行う）。
/// ドラッグしたあとはクリック扱いにならない（EventSystem の仕様）。
/// </summary>
public class BarrelDragItem : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private BarrelGimmickUI owner;
    private int slotIndex;

    /// <summary>
    /// 操作を伝える先と、何番目のアイテムかを設定する
    /// </summary>
    public void Setup(BarrelGimmickUI owner, int slotIndex)
    {
        this.owner = owner;
        this.slotIndex = slotIndex;
    }

    /// <summary>
    /// クリック：回す
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (owner != null) owner.OnClickFloorItem(slotIndex);
    }

    /// <summary>
    /// ドラッグ開始
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnBeginDragFloorItem(slotIndex, eventData);
    }

    /// <summary>
    /// ドラッグ中
    /// </summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnDragFloorItem(slotIndex, eventData);
    }

    /// <summary>
    /// ドラッグ終了：穴の近くなら刺さる、そうでなければ床に落ちる
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        if (owner != null) owner.OnEndDragFloorItem(slotIndex, eventData);
    }
}
