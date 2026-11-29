using UnityEngine;

/// <summary>
/// クリックすると、アイテム詳細パネル（ItemDetailUI）に指定した絵を拡大表示する。
/// アイテムとして持たなくても、部屋の中の手紙やメモなどを詳しく見せたいときに使う。
/// ClickableObject と同じオブジェクトに付ける。ClickableObject の通常の処理（メッセージ表示など）は行われず、押した演出だけ出る。
/// </summary>
[RequireComponent(typeof(ClickableObject))]
public class ClickShowDetail : MonoBehaviour, IClickInterceptor
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 詳細パネルに出すもの")]
    [Tooltip("拡大表示する絵")]
    [SerializeField] private Sprite detailSprite;

    [Tooltip("絵の下に出す説明（空なら出さない）")]
    [TextArea(2, 5)]
    [SerializeField] private string detailMessage = "";

    [Tooltip("詳細パネルの中のギミック（ItemDetailPickupGimmick など）がこの表示を見分けるための ID")]
    [SerializeField] private string detailID = "";

    private Item detailItem;

    // ================================================
    // クリック処理（ClickableObject から呼ばれる）
    // ================================================
    /// <summary>
    /// 詳細パネルを開く
    /// </summary>
    public bool TryInterceptClick()
    {
        if (ItemDetailUI.Instance == null || detailSprite == null)
        {
            Debug.LogWarning("[ClickShowDetail] ItemDetailUI がシーンにないか、絵が設定されていません。");
            return false;
        }

        if (detailItem == null) detailItem = new Item();
        detailItem.id = string.IsNullOrEmpty(detailID) ? name : detailID;
        detailItem.canInspect = true;
        detailItem.detailSprite = detailSprite;
        detailItem.detailMessage = detailMessage;

        ItemDetailUI.Instance.OpenDetail(detailItem);
        return true;
    }
}
