using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// SwapSortGimmick で並べ替えるピース（紙など）。ClickableObject と同じオブジェクトに付ける。
/// 選ぶとアイテム欄のアイテムのように少し大きくなり、アウトラインが付く。
/// </summary>
[RequireComponent(typeof(ClickableObject))]
public class SwapSortPiece : MonoBehaviour, IClickInterceptor
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ このピースの文字")]
    [Tooltip("正解の判定に使う文字（例: H）。同じ文字のピースはどちらを置いても正解になる")]
    [SerializeField] private string letter = "";

    [Header("■ 選んだときの見た目")]
    [Tooltip("選んだときの大きさ（1 = 元の大きさ）")]
    [SerializeField] private float selectedScale = 1.1f;

    [Tooltip("選んだときだけ表示する外枠のオブジェクト（最初は非表示にしておく）。空なら下の設定で自動のアウトラインを付ける")]
    [SerializeField] private GameObject selectOutline;

    [Tooltip("自動のアウトラインの色")]
    [SerializeField] private Color outlineColor = new Color(1f, 0.85f, 0.2f, 1f);

    [Tooltip("自動のアウトラインの太さ")]
    [SerializeField] private Vector2 outlineDistance = new Vector2(4f, -4f);

    private SwapSortGimmick gimmick;
    private Outline autoOutline;

    /// <summary>正解の判定に使う文字</summary>
    public string Letter => letter;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (selectOutline != null)
        {
            selectOutline.SetActive(false);
            return;
        }

        // 外枠のオブジェクトがなければ、画像の形に沿ったアウトラインを付ける
        autoOutline = gameObject.AddComponent<Outline>();
        autoOutline.effectColor = outlineColor;
        autoOutline.effectDistance = outlineDistance;
        autoOutline.enabled = false;
    }

    /// <summary>
    /// SwapSortGimmick に登録する
    /// </summary>
    public void Setup(SwapSortGimmick owner)
    {
        gimmick = owner;
    }

    // ================================================
    // クリック処理（ClickableObject から呼ばれる）
    // ================================================
    /// <summary>
    /// 並べ替えの途中ならギミックにクリックを渡す
    /// </summary>
    public bool TryInterceptClick()
    {
        if (gimmick == null) return false;
        return gimmick.OnPieceClicked(this);
    }

    // ================================================
    // 選択状態
    // ================================================
    /// <summary>
    /// 選択状態の切り替え（外枠の表示 ＋ 拡大アニメーション）
    /// </summary>
    public void SetSelected(bool isSelected)
    {
        if (selectOutline != null) selectOutline.SetActive(isSelected);
        if (autoOutline != null) autoOutline.enabled = isSelected;

        // ClickableObject のクリック演出（ポヨン）がこの後に始まるので、拡大は次のフレームで行う
        float targetScale = isSelected ? selectedScale : 1f;
        DOVirtual.DelayedCall(0f, () =>
        {
            transform.DOKill();
            transform.DOScale(targetScale, 0.1f).SetEase(Ease.OutQuad).SetLink(gameObject);
        }).SetLink(gameObject);
    }
}
