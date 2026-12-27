using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

/// <summary>
/// ドラッグで動かすお椀。
/// ドラッグの操作を受けて、OwanArrangeGimmick に伝える（処理は OwanArrangeGimmick 側で行う）。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class OwanDragItem : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private OwanArrangeGimmick owner;
    private Vector3 baseScale = Vector3.one;
    private Sequence bounceSequence;

    /// <summary>
    /// 操作を伝える先を設定する
    /// </summary>
    public void Setup(OwanArrangeGimmick owner)
    {
        this.owner = owner;
        baseScale = transform.localScale;
    }

    private void OnDisable()
    {
        StopBounce();
    }

    /// <summary>
    /// 押した瞬間
    /// </summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (owner != null) owner.OnPressOwan(this);
    }

    /// <summary>
    /// ボヨンと拡縮する（位置の動きとは別に動くので、ドラッグ中でも最後まで動く）
    /// </summary>
    public void PlayBounce(float strength, float duration)
    {
        StopBounce();

        bounceSequence = DOTween.Sequence()
            .Append(transform.DOScale(baseScale * (1f - strength), duration * 0.2f).SetEase(Ease.OutQuad))
            .Append(transform.DOScale(baseScale * (1f + strength), duration * 0.3f).SetEase(Ease.OutQuad))
            .Append(transform.DOScale(baseScale, duration * 0.5f).SetEase(Ease.OutBack))
            .SetLink(gameObject);
    }

    // ----
    // 拡縮を止めて、元の大きさに戻す
    // ----
    private void StopBounce()
    {
        if (bounceSequence == null) return;

        bounceSequence.Kill();
        bounceSequence = null;
        transform.localScale = baseScale;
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
