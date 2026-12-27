using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// アイテム詳細パネルの絵の上に、別のアイテムをドラッグしてのせるギミック。
/// 例: いちごを選んでスポンジケーキの詳細を開くと、いちごが現れる（持ち物からは消える）。
/// ケーキの上で離すとのって、スポンジケーキがショートケーキに変わる。それ以外の場所で離すと床に落ちて少し弾む。
/// ItemDetailUI と同じ GameObject に付ける。
/// </summary>
public class DetailDragPlaceGimmick : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ アイテム")]
    [Tooltip("詳細を表示する、のせられる側のアイテムの ID")]
    [SerializeField] private string detailItemID = "Item_0910";

    [Tooltip("選んだ状態で詳細を開くと現れるアイテムの ID（現れたら持ち物から消える）")]
    [SerializeField] private string dragItemID = "Item_0909";

    [Tooltip("のせたあと、のせられる側と入れ替わるアイテム")]
    [SerializeField] private Item completedItem;

    [Header("■ ドラッグする絵（位置は、親の絵の中での位置）")]
    [Tooltip("ドラッグする絵（詳細の絵の子に置く。シーンに置いた位置に現れる）")]
    [SerializeField] private Image dragImage;

    [Tooltip("のせる場所（のったときの絵の位置）")]
    [SerializeField] private Vector2 placePosition = new Vector2(7f, 146f);

    [Tooltip("のせる場所からこの距離までに離せばのる（横, 縦）")]
    [SerializeField] private Vector2 placeRange = new Vector2(160f, 90f);

    [Tooltip("床の高さ（落ちたときの絵の Y）")]
    [SerializeField] private float floorY = -160f;

    [Header("■ 動き")]
    [Tooltip("のせる場所へ吸い付く時間（秒）")]
    [SerializeField] private float placeDuration = 0.15f;

    [Tooltip("一番上から床まで落ちる時間（秒）。低いところからは短くなる")]
    [SerializeField] private float fallDuration = 0.4f;

    [Tooltip("床で弾む高さ")]
    [SerializeField] private float bounceHeight = 30f;

    [Tooltip("弾む時間（秒）")]
    [SerializeField] private float bounceDuration = 0.3f;

    [Header("■ できあがったとき")]
    [Tooltip("パネル内に出すメッセージ。画面のどこかをクリックすると消える")]
    [TextArea(2, 5)]
    [SerializeField] private string completedMessage = "いちごのショートケーキできたで！";

    [Tooltip("のってからメッセージを出すまでの時間（秒）")]
    [SerializeField] private float messageDelay = 0.4f;

    [Header("■ パネル内のメッセージ")]
    [Tooltip("メッセージウィンドウのルート（ItemDetailPanel の MessageWindow）")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    private RectTransform dragRect;
    private RectTransform areaRect;
    private Vector2 grabOffset;
    private bool hasAppeared = false;
    private bool isDragging = false;
    private bool isCompleted = false;
    private bool canCloseMessage = false;

    /// <summary>できあがったか</summary>
    public bool IsCompleted => isCompleted;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (dragImage == null) return;

        dragRect = dragImage.rectTransform;
        areaRect = dragRect.parent as RectTransform;

        EventTrigger trigger = dragImage.GetComponent<EventTrigger>();
        if (trigger == null) trigger = dragImage.gameObject.AddComponent<EventTrigger>();
        AddEvent(trigger, EventTriggerType.BeginDrag, OnBeginDragImage);
        AddEvent(trigger, EventTriggerType.Drag, OnDragImage);
        AddEvent(trigger, EventTriggerType.EndDrag, OnEndDragImage);
    }

    private static void AddEvent(EventTrigger trigger, EventTriggerType type, System.Action<PointerEventData> action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => action((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private void OnEnable()
    {
        // 詳細パネルが開かれるたびに、表示中のアイテムに合わせて絵を出し分ける
        Refresh();
    }

    private void OnDisable()
    {
        HideMessageImmediate();
        SettleImmediate();
    }

    private void OnDestroy()
    {
        if (dragRect != null) dragRect.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
    }

    // ================================================
    // 表示
    // ================================================
    // ----
    // 対象の詳細を開いていれば絵を出す。初めて出すのは、アイテムを選んで開いたときだけ
    // ----
    private void Refresh()
    {
        if (dragImage == null) return;

        bool isTarget = ItemDetailUI.Instance != null
            && ItemDetailUI.Instance.CurrentItem != null
            && ItemDetailUI.Instance.CurrentItem.id == detailItemID;

        if (isTarget && !hasAppeared && InventoryManager.Instance != null)
        {
            Item selected = InventoryManager.Instance.SelectedItem;
            if (selected != null && selected.id == dragItemID)
            {
                hasAppeared = true;
                InventoryManager.Instance.RemoveSelectedItem();
            }
        }

        dragImage.gameObject.SetActive(isTarget && hasAppeared);
    }

    // ----
    // 動いている途中で閉じたら、動き終わった位置にしておく
    // ----
    private void SettleImmediate()
    {
        isDragging = false;
        if (dragRect == null || !hasAppeared) return;

        dragRect.DOKill();
        dragRect.localScale = Vector3.one;
        SetPosition(isCompleted ? placePosition : new Vector2(dragRect.localPosition.x, floorY));
    }

    // ================================================
    // ドラッグ
    // ================================================
    private void OnBeginDragImage(PointerEventData eventData)
    {
        if (isCompleted || !TryGetLocalPoint(eventData, out Vector2 localPoint)) return;

        dragRect.DOKill();
        isDragging = true;
        grabOffset = (Vector2)dragRect.localPosition - localPoint;
    }

    private void OnDragImage(PointerEventData eventData)
    {
        if (!isDragging || !TryGetLocalPoint(eventData, out Vector2 localPoint)) return;

        SetPosition(ClampToArea(localPoint + grabOffset));
    }

    private void OnEndDragImage(PointerEventData eventData)
    {
        if (!isDragging) return;
        isDragging = false;

        if (IsOnPlace(dragRect.localPosition)) Place();
        else Fall();
    }

    private bool IsOnPlace(Vector2 position)
    {
        Vector2 distance = position - placePosition;
        return Mathf.Abs(distance.x) <= placeRange.x && Mathf.Abs(distance.y) <= placeRange.y;
    }

    // ----
    // のせる：場所に吸い付いて、アイテムを入れ替え、メッセージを出す
    // ----
    private void Place()
    {
        isCompleted = true;

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.ReplaceItem(detailItemID, completedItem);
        }

        DOTween.Sequence()
            .Append(dragRect.DOLocalMove(ToLocalPosition(placePosition), placeDuration).SetEase(Ease.OutQuad))
            .Append(dragRect.DOPunchScale(new Vector3(0.12f, -0.12f, 0f), 0.3f, 6))
            .InsertCallback(placeDuration + messageDelay, () => ShowMessage(completedMessage))
            .SetUpdate(true)
            .SetTarget(dragRect)
            .SetLink(dragRect.gameObject);
    }

    // ----
    // 落とす：真下の床まで落ちて、少し弾む
    // ----
    private void Fall()
    {
        float height = dragRect.localPosition.y - floorY;
        if (height < 1f) return;

        float rate = Mathf.Clamp01(height / Mathf.Max(1f, areaRect.rect.yMax - floorY));
        float bounce = bounceHeight * rate;
        float halfBounce = bounceDuration * 0.5f;

        DOTween.Sequence()
            .Append(dragRect.DOLocalMoveY(floorY, fallDuration * Mathf.Sqrt(rate)).SetEase(Ease.InQuad))
            .Append(dragRect.DOLocalMoveY(floorY + bounce, halfBounce).SetEase(Ease.OutQuad))
            .Append(dragRect.DOLocalMoveY(floorY, halfBounce).SetEase(Ease.InQuad))
            .SetUpdate(true)
            .SetTarget(dragRect)
            .SetLink(dragRect.gameObject);
    }

    // ================================================
    // 位置の計算
    // ================================================
    private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 localPoint)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            areaRect, eventData.position, eventData.pressEventCamera, out localPoint);
    }

    // ----
    // 絵の枠からはみ出さず、床より下にも行かない位置に収める
    // ----
    private Vector2 ClampToArea(Vector2 position)
    {
        Rect area = areaRect.rect;
        Vector2 half = dragRect.rect.size * 0.5f;
        return new Vector2(
            Mathf.Clamp(position.x, area.xMin + half.x, area.xMax - half.x),
            Mathf.Clamp(position.y, floorY, area.yMax - half.y));
    }

    private Vector3 ToLocalPosition(Vector2 position)
    {
        return new Vector3(position.x, position.y, dragRect.localPosition.z);
    }

    private void SetPosition(Vector2 position)
    {
        dragRect.localPosition = ToLocalPosition(position);
    }

    // ================================================
    // パネル内のメッセージ（DetailLayerGimmick と同じ動き）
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
