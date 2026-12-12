using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// 金魚すくいのギミックパネル（エピソード9）。
/// ポイ（アイテム）を選んで金魚鉢をクリックするとパネルが開く。水の上ではポイがマウスに付いて動き、
/// 押している間はポイが水に入り、離したときに金魚がポイの輪の中にいればすくえる。
/// 水に入れている時間がたまるとポイは破れかけになり、最後は破れて持ち物から消え、拾う場所にまた出てくる。
/// 金魚をすくうとアイテムが手に入り、ポイはもう出てこない。
/// </summary>
public class GoldfishGimmickUI : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 画面全体オーバーレイ")]
    [SerializeField] private CanvasGroup overlayCanvasGroup;
    [SerializeField] private float overlayAlpha = 0.99f;

    [Header("■ メインパネル")]
    [SerializeField] private Transform mainPanelTransform;
    [SerializeField] private Button mainCloseButton;

    [Header("■ モーダル表示演出")]
    [SerializeField] private float popupDuration = 0.25f;
    [SerializeField] private float hideDuration = 0.15f;

    [Header("■ 金魚鉢をクリックしたとき")]
    [Tooltip("このアイテム（ポイ）を選んでいるときだけパネルが開く")]
    [SerializeField] private string poiItemID = "Item_0901";

    [Tooltip("ポイを選ばずにクリックしたときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string noPoiMessage = "金魚。。。？";

    [Tooltip("金魚をすくった後にクリックしたときのメッセージ（パネルは開かない）")]
    [TextArea(2, 5)]
    [SerializeField] private string afterCaughtClickMessage = "水が入ってるだけ";

    [Header("■ 水")]
    [Tooltip("水の範囲（金魚が泳ぐ範囲。押す・離すはここで受け取る。Raycast Target はオン、Pivot は中央にする。金魚とポイはこの子に置き、Anchor は中央にする）")]
    [SerializeField] private RectTransform waterArea;

    [Tooltip("金魚が水の端に近づきすぎないようにする余白")]
    [SerializeField] private Vector2 swimMargin = new Vector2(80f, 60f);

    [Header("■ 金魚")]
    [SerializeField] private Image fishImage;

    [Tooltip("水の中を泳いでいるときの絵")]
    [SerializeField] private Sprite fishWaterSprite;

    [Tooltip("すくい上げたときの絵（水の外）")]
    [SerializeField] private Sprite fishOutSprite;

    [Tooltip("ON: 金魚の絵が右を向いている（OFF: 左を向いている）。泳ぐ向きに合わせて左右を反転する")]
    [SerializeField] private bool fishFacesRight = false;

    [Tooltip("水の中にいるときの金魚の大きさ（1 = 100%）。すくうと 100% に戻る")]
    [SerializeField] private float fishWaterScale = 0.9f;

    [Tooltip("泳ぐ速さ（1 秒に進む距離）")]
    [SerializeField] private float swimSpeed = 120f;

    [Tooltip("行き先を変えるまでの時間（秒。この範囲でランダム）")]
    [SerializeField] private Vector2 turnIntervalRange = new Vector2(1.0f, 2.5f);

    [Tooltip("ポイが水に入っている間に金魚が輪の中（すくえる範囲）に入ると、ポイの中心からこの距離まで逃げる（0 なら逃げない）")]
    [SerializeField] private float fleeDistance = 200f;

    [Tooltip("逃げるときの速さの倍率")]
    [SerializeField] private float fleeSpeedMultiplier = 2.0f;

    [Header("■ ポイ")]
    [Tooltip("マウスに付いて動くポイ（水の範囲の子に置く。Raycast Target はオフ。Pivot の位置が輪の中心＝マウスの位置になる）")]
    [SerializeField] private Image poiImage;

    [SerializeField] private Sprite poiSprite;
    [SerializeField] private Sprite poiWaterSprite;
    [SerializeField] private Sprite poiBrakeSprite;
    [SerializeField] private Sprite poiBrakeWaterSprite;

    [Tooltip("押している間（水に入っている間）のポイの大きさ（1 = 100%）")]
    [SerializeField] private float dipPoiScale = 0.9f;

    [Tooltip("ON: 水の上でポイを出している間、いつものカーソルを隠す")]
    [SerializeField] private bool hideSystemCursor = true;

    [Tooltip("すくえる範囲（ポイの輪の中心からの距離）")]
    [SerializeField] private float catchRadius = 70f;

    [Tooltip("水に入れていられる合計の時間（秒）。超えると破れる")]
    [SerializeField] private float breakTime = 2.5f;

    [Tooltip("この割合を超えると破れた絵になる（0〜1）。1 なら破れた瞬間だけ破れた絵を出す")]
    [Range(0f, 1f)]
    [SerializeField] private float brakeRatio = 1f;

    [Tooltip("破れたときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string brokenMessage = "破れてもーた！";

    [Tooltip("破れてからメッセージを出すまでの時間（秒）")]
    [SerializeField] private float brokenMessageDelay = 0.5f;

    [Tooltip("破れたときに、もう一度拾えるように出すポイ（部屋の Obj_Poi など）。複数あれば順番に 1 つずつ出す")]
    [SerializeField] private ClickableObject[] poiRespawnObjects;

    [Header("■ すくえたとき")]
    [Tooltip("手に入るアイテム")]
    [SerializeField] private Item caughtItem;

    [Tooltip("ON: 獲得メッセージを「〇〇」を\\n手に入れた！ と改行して表示する")]
    [SerializeField] private bool breakLineInGetMessage = false;

    [Tooltip("ON: すくえたとき、持っているポイを持ち物から消す")]
    [SerializeField] private bool removePoiOnCatch = true;

    [Tooltip("すくえた金魚がピクピク動く時間（秒）。終わったらアイテムが手に入る")]
    [SerializeField] private float twitchDuration = 0.8f;

    [Tooltip("ピクピクするときの回転の大きさ（度）")]
    [SerializeField] private float twitchAngle = 12f;

    [Tooltip("ピクピクするときの伸び縮みの大きさ（0.1 = 10%）")]
    [SerializeField] private float twitchScale = 0.1f;

    [Tooltip("ピクピクする細かさ（回数）")]
    [SerializeField] private int twitchVibrato = 12;

    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnCaught;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnCaught;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    private bool isCaught = false;
    private bool hasPoi = false;
    private bool isHovering = false;
    private bool isDipping = false;
    private bool isScooping = false;
    private bool isPoiBroken = false;
    private Tween brokenMessageTween;
    private bool isCursorShown = false;
    private bool canCloseMessage = false;
    private bool isOpening = false;
    private float dipTime = 0f;
    private int nextRespawnIndex = 0;

    private RectTransform fishRect;
    private RectTransform poiRect;
    private Vector2 swimTarget;
    private float turnTimer = 0f;

    /// <summary>金魚をすくったか</summary>
    public bool IsCaught => isCaught;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        if (fishImage != null)
        {
            fishImage.raycastTarget = false;
            fishRect = fishImage.rectTransform;
            if (fishWaterSprite != null) fishImage.sprite = fishWaterSprite;
            SetFishScale(fishWaterScale);
        }

        if (poiImage != null)
        {
            poiImage.raycastTarget = false;
            poiRect = poiImage.rectTransform;
            poiImage.gameObject.SetActive(false);
        }

        if (waterArea != null) AddWaterEvents(waterArea.gameObject);

        PickNextSwimTarget();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDisable()
    {
        isHovering = false;
        isDipping = false;
        SetCursorShown(false);
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (fishRect != null) fishRect.DOKill();
        if (poiRect != null) poiRect.DOKill();
        SetCursorShown(false);
    }

    // ----
    // 水の上にマウスが乗った・外れた・押した・離したを受け取る
    // ----
    private void AddWaterEvents(GameObject target)
    {
        var trigger = target.GetComponent<EventTrigger>();
        if (trigger == null) trigger = target.AddComponent<EventTrigger>();

        AddEvent(trigger, EventTriggerType.PointerEnter, _ => isHovering = true);
        AddEvent(trigger, EventTriggerType.PointerExit, _ => isHovering = false);
        AddEvent(trigger, EventTriggerType.PointerDown, _ => OnPressWater());
        AddEvent(trigger, EventTriggerType.PointerUp, _ => OnReleaseWater());
    }

    private static void AddEvent(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(action);
        trigger.triggers.Add(entry);
    }

    // ================================================
    // 毎フレームの処理（金魚が泳ぐ・ポイが付いて動く・破れる）
    // ================================================
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (!isCaught && !isScooping) Swim(dt);

        // ポイの表示とマウスへの追従
        SetCursorShown(hasPoi && !isCaught && !isScooping && (isHovering || isDipping));
        if (isCursorShown) FollowMouse();

        // 水に入れている間は破れていく
        if (isDipping && hasPoi)
        {
            dipTime += dt;
            UpdatePoiSprite();
            if (dipTime >= breakTime) BreakPoi();
        }

        if (canCloseMessage && Input.GetMouseButtonDown(0))
        {
            HideMessage();
        }
    }

    // ================================================
    // 金魚
    // ================================================
    // ----
    // 行き先に向かって泳ぐ。ポイが近くで水に入っていたら逃げる
    // ----
    private void Swim(float dt)
    {
        if (fishRect == null || waterArea == null) return;

        float speed = swimSpeed;

        // ポイが水に入っている間に、金魚が輪の中に入ったら速く泳いで逃げる
        if (isDipping && hasPoi && fleeDistance > 0f && poiRect != null)
        {
            Vector2 away = fishRect.anchoredPosition - poiRect.anchoredPosition;
            if (away.sqrMagnitude <= catchRadius * catchRadius)
            {
                if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
                swimTarget = ClampToWater(fishRect.anchoredPosition + away.normalized * fleeDistance);
                speed *= fleeSpeedMultiplier;
                turnTimer = Random.Range(turnIntervalRange.x, turnIntervalRange.y);
            }
        }

        turnTimer -= dt;
        Vector2 position = fishRect.anchoredPosition;
        if (turnTimer <= 0f || (swimTarget - position).sqrMagnitude < 25f) PickNextSwimTarget();

        Vector2 next = Vector2.MoveTowards(position, swimTarget, speed * dt);
        fishRect.anchoredPosition = next;

        // 泳ぐ向きに合わせて左右を反転する
        float dx = next.x - position.x;
        if (Mathf.Abs(dx) > 0.01f)
        {
            bool goingRight = dx > 0f;
            Vector3 scale = fishRect.localScale;
            scale.x = Mathf.Abs(scale.x) * (goingRight == fishFacesRight ? 1f : -1f);
            fishRect.localScale = scale;
        }
    }

    // ----
    // 金魚の大きさを変える（左右の向きはそのまま）
    // ----
    private void SetFishScale(float size)
    {
        if (fishRect == null) return;
        float sign = fishRect.localScale.x < 0f ? -1f : 1f;
        fishRect.localScale = new Vector3(sign * size, size, 1f);
    }

    private void PickNextSwimTarget()
    {
        turnTimer = Random.Range(turnIntervalRange.x, turnIntervalRange.y);
        if (waterArea == null) return;

        Rect rect = waterArea.rect;
        swimTarget = new Vector2(
            Random.Range(rect.xMin + swimMargin.x, rect.xMax - swimMargin.x),
            Random.Range(rect.yMin + swimMargin.y, rect.yMax - swimMargin.y));
    }

    private Vector2 ClampToWater(Vector2 point)
    {
        Rect rect = waterArea.rect;
        return new Vector2(
            Mathf.Clamp(point.x, rect.xMin + swimMargin.x, rect.xMax - swimMargin.x),
            Mathf.Clamp(point.y, rect.yMin + swimMargin.y, rect.yMax - swimMargin.y));
    }

    // ================================================
    // ポイ
    // ================================================
    // ----
    // 押した：ポイを水に入れる
    // ----
    private void OnPressWater()
    {
        if (!hasPoi || isCaught || isScooping) return;
        if (messageWindowObject != null && messageWindowObject.activeSelf) return;

        isDipping = true;
        UpdatePoiSprite();
        SetPoiBelowFish(true);
    }

    // ----
    // 離した：ポイを上げる。金魚が輪の中にいればすくえる
    // ----
    private void OnReleaseWater()
    {
        if (!isDipping) return;

        isDipping = false;
        if (!hasPoi) return;

        UpdatePoiSprite();

        if (fishRect != null && poiRect != null
            && (fishRect.anchoredPosition - poiRect.anchoredPosition).sqrMagnitude <= catchRadius * catchRadius)
        {
            // すくえた：ポイは金魚の下のまま
            Catch();
        }
        else
        {
            // すくえなかった：ポイを金魚の上に戻す
            SetPoiBelowFish(false);
        }
    }

    // ----
    // ON: ポイを金魚の下に重ねる（水に入っている・すくったとき） / OFF: 金魚の上に重ねる
    // ----
    private void SetPoiBelowFish(bool below)
    {
        if (poiRect == null || fishRect == null || poiRect.parent != fishRect.parent) return;

        int fishIndex = fishRect.GetSiblingIndex();
        int poiIndex = poiRect.GetSiblingIndex();
        if (below && poiIndex > fishIndex) poiRect.SetSiblingIndex(fishIndex);
        else if (!below && poiIndex < fishIndex) poiRect.SetSiblingIndex(fishIndex);
    }

    // ----
    // 破れ具合と、水に入っているかに合わせてポイの絵を切り替える
    // ----
    private void UpdatePoiSprite()
    {
        if (poiImage == null) return;

        bool isBrake = breakTime > 0f && dipTime >= breakTime * brakeRatio;
        Sprite sprite = isBrake
            ? (isDipping ? poiBrakeWaterSprite : poiBrakeSprite)
            : (isDipping ? poiWaterSprite : poiSprite);
        if (sprite != null) poiImage.sprite = sprite;

        SetPoiScale(isDipping);
    }

    // ----
    // ON: 水に入っているときの大きさ / OFF: 元の大きさ
    // ----
    private void SetPoiScale(bool dipping)
    {
        if (poiRect == null) return;
        poiRect.localScale = Vector3.one * (dipping ? dipPoiScale : 1f);
    }

    // ----
    // ポイが破れた：持ち物から消して、拾う場所にまた出す
    // ----
    private void BreakPoi()
    {
        isDipping = false;
        hasPoi = false;
        dipTime = 0f;

        // 破れたポイはメッセージを閉じるまでその場に残す
        isPoiBroken = true;
        if (poiImage != null && poiBrakeWaterSprite != null) poiImage.sprite = poiBrakeWaterSprite;
        SetPoiScale(true);
        SetCursorShown(false);

        if (InventoryManager.Instance != null) InventoryManager.Instance.RemoveItemByID(poiItemID);

        RespawnPoi();

        // 少し間をあけてからメッセージを出す
        if (brokenMessageTween != null) brokenMessageTween.Kill();
        brokenMessageTween = DOVirtual.DelayedCall(brokenMessageDelay, () =>
            {
                brokenMessageTween = null;
                ShowMessage(brokenMessage);
            })
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    // ----
    // もう一度拾えるように、ポイを 1 つ出す（複数あれば順番に）
    // ----
    private void RespawnPoi()
    {
        if (poiRespawnObjects == null || poiRespawnObjects.Length == 0) return;

        for (int i = 0; i < poiRespawnObjects.Length; i++)
        {
            ClickableObject target = poiRespawnObjects[(nextRespawnIndex + i) % poiRespawnObjects.Length];
            if (target == null) continue;

            nextRespawnIndex = (nextRespawnIndex + i + 1) % poiRespawnObjects.Length;
            target.ResetItemPickup();
            target.gameObject.SetActive(true);
            return;
        }
    }

    // ================================================
    // すくえたとき
    // ================================================
    private void Catch()
    {
        isCaught = true;
        isScooping = true;

        if (fishImage != null && fishOutSprite != null) fishImage.sprite = fishOutSprite;

        // 金魚はその場で止まり、ポイの上でピクピク動く
        if (fishRect != null && twitchDuration > 0f)
        {
            fishRect.DOKill();
            SetFishScale(1f);
            Vector3 baseScale = fishRect.localScale;
            Vector3 punchScale = new Vector3(Mathf.Sign(baseScale.x) * twitchScale, twitchScale, 0f);

            DOTween.Sequence()
                .Append(fishRect.DOPunchRotation(new Vector3(0f, 0f, twitchAngle), twitchDuration, twitchVibrato, 1f))
                .Join(fishRect.DOPunchScale(punchScale, twitchDuration, twitchVibrato, 1f))
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    fishRect.localRotation = Quaternion.identity;
                    fishRect.localScale = baseScale;
                    OnScooped();
                });
        }
        else
        {
            OnScooped();
        }
    }

    // ----
    // すくい上げ終わった：アイテムを渡して、メッセージを出す
    // ----
    private void OnScooped()
    {
        isScooping = false;
        hasPoi = false;
        SetCursorShown(false);

        // すくった金魚とポイは鉢から消す（金魚は持ち物に入る）
        if (poiImage != null) poiImage.gameObject.SetActive(false);
        if (fishImage != null) fishImage.gameObject.SetActive(false);

        if (InventoryManager.Instance != null)
        {
            if (removePoiOnCatch) InventoryManager.Instance.RemoveItemByID(poiItemID);
            if (caughtItem != null && !string.IsNullOrEmpty(caughtItem.id)) InventoryManager.Instance.AddItem(caughtItem);
        }

        SetActiveAll(hideObjectsOnCaught, false);
        SetActiveAll(showObjectsOnCaught, true);

        ShowMessage(BuildItemGetMessage());
    }

    private string BuildItemGetMessage()
    {
        string itemNameText = caughtItem != null && !string.IsNullOrEmpty(caughtItem.itemName) ? caughtItem.itemName : "アイテム";
        string separator = breakLineInGetMessage ? "\n" : "";
        return $"「{itemNameText}」を{separator}手に入れた！";
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;

        foreach (var obj in objects)
        {
            if (obj != null) obj.SetActive(active);
        }
    }

    // ================================================
    // カーソル（ポイ）
    // ================================================
    private void SetCursorShown(bool shown)
    {
        if (isCursorShown == shown) return;
        isCursorShown = shown;

        if (poiImage != null)
        {
            poiImage.gameObject.SetActive(shown || isScooping || isPoiBroken);
            if (shown) SetPoiBelowFish(isDipping);
        }
        if (hideSystemCursor) Cursor.visible = !shown;
    }

    private void FollowMouse()
    {
        if (poiRect == null || waterArea == null) return;

        Canvas canvas = poiImage.canvas != null ? poiImage.canvas.rootCanvas : null;
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(waterArea, Input.mousePosition, cam, out Vector2 localPoint))
        {
            // 水の範囲の中心が anchoredPosition の 0 になるように合わせる
            poiRect.anchoredPosition = localPoint - waterArea.rect.center;
        }
    }

    // ================================================
    // 表示・非表示
    // ================================================
    /// <summary>
    /// 金魚鉢をクリックしたとき：ポイを選んでいればパネルを開く。すくった後はメッセージだけを出す
    /// </summary>
    public void OnClickBowl()
    {
        if (isCaught)
        {
            ShowRoomMessage(afterCaughtClickMessage);
            return;
        }

        Item selected = InventoryManager.Instance != null ? InventoryManager.Instance.SelectedItem : null;
        if (selected == null || selected.id != poiItemID)
        {
            ShowRoomMessage(noPoiMessage);
            return;
        }

        hasPoi = true;
        OpenPanel();
    }

    private static void ShowRoomMessage(string message)
    {
        if (!string.IsNullOrEmpty(message) && MessageUI.Instance != null) MessageUI.Instance.ShowMessage(message);
    }

    /// <summary>
    /// パネルを開く（暗い背景をフェードイン、メインパネルをポヨンと拡大）
    /// </summary>
    public void OpenPanel()
    {
        isOpening = true;
        gameObject.SetActive(true);
        isOpening = false;

        UpdatePoiSprite();

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.DOKill();
            overlayCanvasGroup.alpha = 0f;
            overlayCanvasGroup.DOFade(overlayAlpha, popupDuration).SetUpdate(true);
        }

        if (mainPanelTransform != null)
        {
            mainPanelTransform.DOKill();
            mainPanelTransform.gameObject.SetActive(true);
            mainPanelTransform.localScale = Vector3.one * 0.5f;
            mainPanelTransform.DOScale(Vector3.one, popupDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);
        }
    }

    /// <summary>
    /// パネルを閉じる（縮小＋フェードアウト）
    /// </summary>
    public void ClosePanel()
    {
        isDipping = false;
        SetCursorShown(false);

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.DOKill();
            overlayCanvasGroup.DOFade(0f, hideDuration).SetUpdate(true);
        }

        if (mainPanelTransform != null && mainPanelTransform.gameObject.activeSelf)
        {
            mainPanelTransform.DOKill();
            mainPanelTransform.DOScale(Vector3.one * 0.5f, hideDuration)
                .SetEase(Ease.InBack)
                .SetUpdate(true)
                .OnComplete(HideImmediate);
        }
        else
        {
            HideImmediate();
        }
    }

    /// <summary>
    /// 即時非表示
    /// </summary>
    public void HideImmediate()
    {
        if (brokenMessageTween != null)
        {
            brokenMessageTween.Kill();
            brokenMessageTween = null;
        }
        HideMessageImmediate();
        isDipping = false;
        SetCursorShown(false);

        if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;

        if (mainPanelTransform != null)
        {
            mainPanelTransform.localScale = Vector3.zero;
            mainPanelTransform.gameObject.SetActive(false);
        }

        gameObject.SetActive(false);
    }

    // ================================================
    // パネル内のメッセージ（ItemDetailPickupGimmick と同じ動き）
    // ================================================
    private void ShowMessage(string text)
    {
        if (string.IsNullOrEmpty(text) || messageWindowObject == null) return;

        if (messageText != null) messageText.text = text;

        canCloseMessage = false;
        Transform messageTransform = messageWindowObject.transform;
        messageWindowObject.SetActive(true);
        messageTransform.SetAsLastSibling();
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
        ClearBrokenPoi();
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
        ClearBrokenPoi();
        if (messageWindowObject == null) return;

        messageWindowObject.transform.DOKill();
        messageWindowObject.transform.localScale = Vector3.one;
        messageWindowObject.SetActive(false);
    }

    // ----
    // その場に残していた破れたポイを消し、絵を元に戻す
    // ----
    private void ClearBrokenPoi()
    {
        if (!isPoiBroken) return;

        isPoiBroken = false;
        if (poiImage != null)
        {
            if (poiSprite != null) poiImage.sprite = poiSprite;
            SetPoiScale(false);
            if (!isCursorShown) poiImage.gameObject.SetActive(false);
        }
    }
}
