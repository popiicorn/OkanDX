using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// アイテム詳細パネルの絵の上に重ねた絵を、指定したアイテムを選んだ状態でクリックするたびに 1 段ずつ進めるギミック。
/// 例: 軍手を選んで割れた額縁のガラスを 3 回クリックして取り除くと、額縁のアイテムが別のアイテムに変わる。
/// ItemDetailUI と同じ GameObject に付ける。重ねた絵は、対象のアイテムの詳細を表示しているときだけ見える。
/// </summary>
public class DetailLayerGimmick : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 表示する詳細")]
    [Tooltip("このアイテムの詳細を表示しているときだけ、重ねた絵（layerRoot）を見せる")]
    [SerializeField] private string[] detailItemIDs = { "Item_0813", "Item_0812" };

    [Tooltip("重ねた絵をまとめた親（詳細の絵の子に置く）")]
    [SerializeField] private GameObject layerRoot;

    [Header("■ 段階")]
    [Tooltip("クリックで進める絵（上から順に 1 段目、2 段目…）。今の段の絵だけが表示され、クリックすると次の段に進む")]
    [SerializeField] private Image[] stepImages;

    [Tooltip("このアイテムを選んでいるときだけクリックで進む（違うときは何も起きない）")]
    [SerializeField] private string requiredItemID = "Item_0807";

    [Tooltip("絵の透明な部分はクリックに反応しないようにする（0 なら四角い範囲すべてが反応する）。使うには絵の Read/Write をオンにする")]
    [Range(0f, 1f)]
    [SerializeField] private float alphaHitThreshold = 0.1f;

    [Header("■ 全部進んだとき")]
    [Tooltip("持ち物の中で入れ替えるアイテムの ID")]
    [SerializeField] private string replaceFromItemID = "Item_0813";

    [Tooltip("入れ替えたあとのアイテム")]
    [SerializeField] private Item replaceToItem;

    [Tooltip("パネル内に出すメッセージ（空なら出さない）。画面のどこかをクリックすると消える")]
    [TextArea(2, 5)]
    [SerializeField] private string completedMessage = "メモを発見した！";

    [Header("■ パネル内のメッセージ")]
    [Tooltip("メッセージウィンドウのルート（ItemDetailPanel の MessageWindow）")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    private int currentStep = 0;
    private bool canCloseMessage = false;

    /// <summary>全部進んだか</summary>
    public bool IsCompleted => stepImages == null || currentStep >= stepImages.Length;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (stepImages == null) return;

        for (int i = 0; i < stepImages.Length; i++)
        {
            Image image = stepImages[i];
            if (image == null) continue;

            // 絵の描かれている部分だけクリックできるようにする（Read/Write がオフの絵では使えないので無視する）
            if (alphaHitThreshold > 0f && image.sprite != null && image.sprite.texture != null && image.sprite.texture.isReadable)
            {
                image.alphaHitTestMinimumThreshold = alphaHitThreshold;
            }

            var button = image.GetComponent<Button>();
            if (button == null) button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;

            int index = i;
            button.onClick.AddListener(() => OnClickStep(index));
        }
    }

    private void OnEnable()
    {
        // 詳細パネルが開かれるたびに、表示中のアイテムに合わせて重ねた絵を出し分ける
        Refresh();
    }

    private void OnDisable()
    {
        HideMessageImmediate();
    }

    private void OnDestroy()
    {
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
    }

    // ================================================
    // 表示の切り替え
    // ================================================
    /// <summary>
    /// 表示中のアイテムと今の段に合わせて、重ねた絵を表示する
    /// </summary>
    public void Refresh()
    {
        if (layerRoot != null) layerRoot.SetActive(IsTargetDetailShown());

        if (stepImages == null) return;
        for (int i = 0; i < stepImages.Length; i++)
        {
            if (stepImages[i] != null) stepImages[i].gameObject.SetActive(i == currentStep);
        }
    }

    // ----
    // 対象のアイテムの詳細を表示しているか
    // ----
    private bool IsTargetDetailShown()
    {
        if (ItemDetailUI.Instance == null || ItemDetailUI.Instance.CurrentItem == null) return false;

        string currentID = ItemDetailUI.Instance.CurrentItem.id;
        foreach (var id in detailItemIDs)
        {
            if (id == currentID) return true;
        }
        return false;
    }

    // ================================================
    // クリック
    // ================================================
    // ----
    // 今の段の絵をクリックしたとき：指定したアイテムを選んでいれば次の段へ
    // ----
    private void OnClickStep(int index)
    {
        if (index != currentStep || IsCompleted) return;

        Item selected = InventoryManager.Instance != null ? InventoryManager.Instance.SelectedItem : null;
        if (selected == null || selected.id != requiredItemID) return;

        currentStep++;
        Refresh();

        if (IsCompleted) Complete();
    }

    // ----
    // 全部進んだとき：アイテムを入れ替えて、メッセージを出す
    // ----
    private void Complete()
    {
        if (InventoryManager.Instance != null && replaceToItem != null && !string.IsNullOrEmpty(replaceToItem.id))
        {
            InventoryManager.Instance.ReplaceItem(replaceFromItemID, replaceToItem);
        }

        ShowMessage(completedMessage);
    }

    // ================================================
    // パネル内のメッセージ（ItemDetailPickupGimmick と同じ動き）
    // ================================================
    private void Update()
    {
        if (canCloseMessage && Input.GetMouseButtonDown(0))
        {
            HideMessage();
        }
    }

    private void ShowMessage(string text)
    {
        if (string.IsNullOrEmpty(text) || messageWindowObject == null) return;

        if (messageText != null) messageText.text = text;

        canCloseMessage = false;
        Transform messageTransform = messageWindowObject.transform;
        messageWindowObject.SetActive(true);
        messageTransform.DOKill();
        messageTransform.localScale = Vector3.one * messageStartScale;
        messageTransform.DOScale(Vector3.one, messagePopupDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true)
            .SetLink(messageWindowObject)
            .OnComplete(() => canCloseMessage = true);
    }

    private void HideMessage()
    {
        canCloseMessage = false;
        if (messageWindowObject == null || !messageWindowObject.activeSelf) return;

        Transform messageTransform = messageWindowObject.transform;
        messageTransform.DOKill();
        messageTransform.DOScale(Vector3.one * messageStartScale, messageHideDuration)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .SetLink(messageWindowObject)
            .OnComplete(() => messageWindowObject.SetActive(false));
    }

    private void HideMessageImmediate()
    {
        canCloseMessage = false;
        if (messageWindowObject == null) return;

        messageWindowObject.transform.DOKill();
        messageWindowObject.transform.localScale = Vector3.one;
        messageWindowObject.SetActive(false);
    }
}
