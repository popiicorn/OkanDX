using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// 樽（刺して飛び出すおもちゃ）のギミックパネル（エピソード8）。
/// 指定したアイテム（クロコゲ人形）を選んで樽をクリックすると、人形をセットして樽を揺らす。
/// セットした後は、アイテムを選んで樽をクリックすると、そのアイテムをパネルの床に置いてパネルを開く。
/// 床のアイテムはクリックで時計回りに 90 度ずつ回り、正しい向き（Z = 0）で穴の近くにドロップすると刺さる。
/// そうでなければ床に落ちる（向きはそのまま）。全部刺さると「飛ぶで！」と出て、パネルを閉じると人形が飛び出す。
/// </summary>
public class BarrelGimmickUI : MonoBehaviour
{
    [System.Serializable]
    public class BarrelSlot
    {
        [Tooltip("このアイテムを選んで樽をクリックすると、床に置く")]
        public string itemID;

        [Tooltip("床に置く画像（クリックで回す・ドラッグで動かす）")]
        public RectTransform floorItem;

        [Tooltip("刺さったときに表示する画像（樽に刺さった状態）")]
        public GameObject setObject;

        [Tooltip("刺さったときに、部屋の樽にも表示するもの（空なら何もしない。最初は非表示になる）")]
        public GameObject roomSetObject;

        [Tooltip("穴の位置と大きさ（この範囲にアイテムの画像が重なった状態でドロップすると刺さる）")]
        public RectTransform hole;

        [Tooltip("床に置くときの位置（X）")]
        public float startX;

        [Tooltip("床に置くときの向き（時計回りに 90 度 × この回数。0 なら正しい向き）")]
        [Range(0, 3)]
        public int startStep = 1;

        [System.NonSerialized] public int state;          // 0: まだ置いていない / 1: 床にある / 2: 刺さった
        [System.NonSerialized] public int step;           // 時計回りに 90 度回した回数（0〜3）
        [System.NonSerialized] public float angle;        // 回した合計の角度
        [System.NonSerialized] public Vector2 grabOffset; // つかんだ位置とアイテムの中心のずれ
    }

    private const int STATE_NONE = 0;
    private const int STATE_FLOOR = 1;
    private const int STATE_SET = 2;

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

    [Header("■ 人形のセット（パネルを開く前の準備）")]
    [Tooltip("このアイテムを選んで樽をクリックすると、セットする")]
    [SerializeField] private string requiredItemID = "Item_0808";

    [Tooltip("セットしたらアイテムを持ち物から消すか")]
    [SerializeField] private bool consumeItem = true;

    [Tooltip("セットしたときに表示するオブジェクト（樽に入った人形）")]
    [SerializeField] private GameObject[] showObjectsOnInsert;

    [Tooltip("セットしたときに揺らす（ShakeTargetOnEnable の揺れを使う）")]
    [SerializeField] private ShakeTargetOnEnable shakeOnInsert;

    [Tooltip("セットする前に、このアイテム詳細から拾っておく必要がある（空なら確認しない）。拾うのは ItemDetailPickupGimmick")]
    [SerializeField] private ItemDetailPickupGimmick requiredPickup;

    [Tooltip("拾っておく必要があるアイテム詳細の ID（ItemDetailPickupGimmick の Detail Item ID）")]
    [SerializeField] private string requiredPickupDetailID = "Item_0808";

    [Tooltip("まだ拾っていないときに、セットしようとしたときのメッセージ（セットしない）")]
    [TextArea(2, 5)]
    [SerializeField] private string notPickedMessage = "うまく入らない？";

    [Tooltip("セットする前に、アイテムを選ばずに（違うアイテムで）クリックしたときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string noItemMessage = "なにか飛ばしたい";

    [Header("■ 刺すアイテム")]
    [Tooltip("床に置いて、樽に刺すアイテム")]
    [SerializeField] private BarrelSlot[] slots;

    [Tooltip("床のアイテムを入れる枠（この中の座標で動かす。ドラッグできる範囲もこの枠の中）")]
    [SerializeField] private RectTransform floorArea;

    [Tooltip("床の高さ（floorArea の中の Y）。アイテムの下の端がここに乗る")]
    [SerializeField] private float floorY = -300f;

    [Tooltip("床に落ちる速さ（大きいほど速く落ちる）")]
    [SerializeField] private float fallGravity = 9000f;

    [Tooltip("床に落ちたあとに跳ねる高さ（1 回目、2 回目…）")]
    [SerializeField] private float[] fallBounceHeights = { 40f, 12f };

    [Tooltip("1 回跳ねるのにかける時間（秒）")]
    [SerializeField] private float fallBounceDuration = 0.16f;

    [Tooltip("刺さる判定のおまけ（穴からこの距離までなら、重なっていなくても刺さる）")]
    [SerializeField] private float snapMargin = 20f;

    [Header("■ 樽の動き")]
    [Tooltip("刺さったときにポヨンとさせ、全部刺さったときにカタカタ揺らす樽（Pivot を樽の下の端にしておく）")]
    [SerializeField] private RectTransform barrelTarget;

    [Tooltip("刺さったときのポヨンの大きさ（1 からどれだけ大きくなるか）")]
    [SerializeField] private float stickPopScale = 0.06f;

    [Tooltip("刺さったときのポヨンにかける時間（秒）")]
    [SerializeField] private float stickPopDuration = 0.25f;

    [Tooltip("全部刺さったときに左右に傾く角度（度）")]
    [SerializeField] private float solvedShakeAngle = 3f;

    [Tooltip("全部刺さったときの揺れの速さ（片側に傾くのにかける時間・秒）")]
    [SerializeField] private float solvedShakeInterval = 0.05f;

    [Header("■ 全部刺さったとき")]
    [Tooltip("パネル内に出すメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "飛ぶで！";

    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnSolved;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnSolved;

    [Header("■ 全部刺さった後にパネルを閉じたら、オブジェクトが飛ぶ")]
    [Tooltip("パネルを閉じてから飛ぶまでの時間（秒）")]
    [SerializeField] private float launchDelay = 0.4f;

    [Tooltip("パネルを閉じてから、飛んだオブジェクトが着地して跳ね終わるまで表示して、画面のクリックを止める板（画面全体を覆う透明な Image。最初は非表示にしておく）")]
    [SerializeField] private GameObject launchInputBlocker;

    [Tooltip("飛ぶときに非表示にするオブジェクト（樽に入った人形など）")]
    [SerializeField] private GameObject[] hideObjectsOnLaunch;

    [Tooltip("飛ぶときに表示するオブジェクト（その場に残る人形など）")]
    [SerializeField] private GameObject[] showObjectsOnLaunch;

    [Tooltip("表示して飛ばすオブジェクト（部屋の樽など）")]
    [SerializeField] private RectTransform launchObject;

    [Header("■ 人形が飛ぶときに、部屋の樽を転がす")]
    [Tooltip("転がす樽（部屋に置いてある樽。空なら転がさない）")]
    [SerializeField] private RectTransform rollTarget;

    [Tooltip("倒れるときの支点（樽の Pivot からの位置。樽の下の端の左の角など）")]
    [SerializeField] private Vector2 rollCorner = new Vector2(-98f, 0f);

    [Tooltip("倒れる角度（度。プラスで左に倒れる、マイナスで右に倒れる）")]
    [SerializeField] private float rollAngle = 90f;

    [Tooltip("倒れながら動く距離（地面まで落とす分など。親の中の座標）")]
    [SerializeField] private Vector2 rollOffset = new Vector2(-30f, -127f);

    [Tooltip("倒れるのにかける時間（秒。最後にバウンドする）")]
    [SerializeField] private float rollDuration = 0.8f;

    [Tooltip("人形が飛び始めてから倒れ始めるまでの時間（秒）")]
    [SerializeField] private float rollDelay = 0f;

    [Tooltip("飛んだ後に樽をクリックしたときのメッセージ（パネルは開かない）")]
    [TextArea(2, 5)]
    [SerializeField] private string afterLaunchClickMessage = "もう飛ばすものがない";

    [Tooltip("飛んでいる間の親（指定すると、その親の最後の子に移して一番手前に出す。空なら親も表示順も変えない）")]
    [SerializeField] private RectTransform flightParent;

    [Tooltip("着地する位置（オブジェクトの中心。flightParent を指定したらその中の座標、空なら今の親の中の座標）")]
    [SerializeField] private Vector2 landingPosition = new Vector2(250f, 40f);

    [Tooltip("飛び上がる高さ")]
    [SerializeField] private float launchJumpPower = 800f;

    [Tooltip("飛んでから着地するまでの時間（秒）")]
    [SerializeField] private float launchDuration = 1.2f;

    [Tooltip("ON: 飛んでいる間に回して、着地したときの回転 Z を landingAngle にする")]
    [SerializeField] private bool useLandingAngle = false;

    [Tooltip("着地したときの回転 Z（度）")]
    [SerializeField] private float landingAngle = -70f;

    [Tooltip("着地後に跳ねる高さ（1 回目、2 回目…）")]
    [SerializeField] private float[] bounceHeights = { 80f, 30f };

    [Tooltip("1 回跳ねるのにかける時間（秒）")]
    [SerializeField] private float bounceDuration = 0.3f;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    private bool isInserted = false;
    private bool isSolved = false;
    private bool hasLaunched = false;
    private bool canCloseMessage = false;
    private bool isOpening = false;
    private int draggingIndex = -1;

    /// <summary>人形をセットしたか</summary>
    public bool IsInserted => isInserted;

    /// <summary>全部刺さったか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        SetupSlots();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
    }

    // ----
    // 床のアイテムと刺さった画像を、最初は隠しておく
    // ----
    private void SetupSlots()
    {
        if (slots == null) return;

        for (int i = 0; i < slots.Length; i++)
        {
            BarrelSlot slot = slots[i];
            if (slot == null) continue;

            slot.state = STATE_NONE;
            if (slot.setObject != null) slot.setObject.SetActive(false);
            if (slot.roomSetObject != null) slot.roomSetObject.SetActive(false);

            if (slot.floorItem == null) continue;
            slot.floorItem.gameObject.SetActive(false);

            BarrelDragItem dragItem = slot.floorItem.GetComponent<BarrelDragItem>();
            if (dragItem == null) dragItem = slot.floorItem.gameObject.AddComponent<BarrelDragItem>();
            dragItem.Setup(this, i);
        }
    }

    // ================================================
    // 樽をクリックしたとき
    // ================================================
    /// <summary>
    /// 樽をクリックしたとき：人形をセットする前はセット（またはメッセージ）、
    /// セットした後は、選んでいるアイテムを床に置いてからパネルを開く
    /// </summary>
    public void OnClickBarrel()
    {
        if (hasLaunched)
        {
            if (!string.IsNullOrEmpty(afterLaunchClickMessage) && MessageUI.Instance != null)
            {
                MessageUI.Instance.ShowMessage(afterLaunchClickMessage);
            }
            return;
        }

        if (isInserted)
        {
            if (!isSolved) TryPlaceSelectedItem();
            OpenPanel();
            return;
        }

        Item selected = InventoryManager.Instance != null ? InventoryManager.Instance.SelectedItem : null;
        if (selected != null && selected.id == requiredItemID)
        {
            // 人形の詳細から軍手を拾う前に人形を入れると、軍手が取れなくなるので入れない
            if (requiredPickup != null && !requiredPickup.HasPicked(requiredPickupDetailID))
            {
                if (!string.IsNullOrEmpty(notPickedMessage) && MessageUI.Instance != null)
                {
                    MessageUI.Instance.ShowMessage(notPickedMessage);
                }
                return;
            }

            if (consumeItem) InventoryManager.Instance.RemoveSelectedItem();
            SetActiveAll(showObjectsOnInsert, true);
            if (shakeOnInsert != null) shakeOnInsert.PlayShake();
            isInserted = true;
            return;
        }

        if (!string.IsNullOrEmpty(noItemMessage) && MessageUI.Instance != null)
        {
            MessageUI.Instance.ShowMessage(noItemMessage);
        }
    }

    // ----
    // 選んでいるアイテムが刺すアイテムなら、持ち物から消して床に置く
    // ----
    private void TryPlaceSelectedItem()
    {
        if (InventoryManager.Instance == null || slots == null) return;

        Item selected = InventoryManager.Instance.SelectedItem;
        if (selected == null) return;

        foreach (var slot in slots)
        {
            if (slot == null || slot.floorItem == null) continue;
            if (slot.state != STATE_NONE || slot.itemID != selected.id) continue;

            InventoryManager.Instance.RemoveSelectedItem();

            slot.state = STATE_FLOOR;
            slot.step = slot.startStep;
            slot.angle = -90f * slot.step;
            slot.floorItem.DOKill();
            slot.floorItem.localRotation = Quaternion.Euler(0f, 0f, slot.angle);
            slot.floorItem.gameObject.SetActive(true);
            slot.floorItem.SetAsLastSibling();
            slot.floorItem.anchoredPosition = new Vector2(slot.startX, GetRestY(slot));
            return;
        }
    }

    // ================================================
    // 床のアイテムの操作（BarrelDragItem から呼ばれる）
    // ================================================
    /// <summary>
    /// 床のアイテムをクリック：時計回りに 90 度、パッと回す（回したあと床に乗り直す）
    /// </summary>
    public void OnClickFloorItem(int index)
    {
        BarrelSlot slot = GetFloorSlot(index);
        if (slot == null || draggingIndex >= 0) return;

        slot.step = (slot.step + 1) % 4;
        slot.angle = -90f * slot.step;

        RectTransform item = slot.floorItem;
        item.DOKill();
        item.localRotation = Quaternion.Euler(0f, 0f, slot.angle);
        item.anchoredPosition = new Vector2(item.anchoredPosition.x, GetRestY(slot));
    }

    /// <summary>
    /// 床のアイテムのドラッグ開始
    /// </summary>
    public void OnBeginDragFloorItem(int index, PointerEventData eventData)
    {
        BarrelSlot slot = GetFloorSlot(index);
        if (slot == null || draggingIndex >= 0) return;

        draggingIndex = index;

        // 落ちている途中なら止めてから動かす
        RectTransform item = slot.floorItem;
        item.DOKill();
        item.SetAsLastSibling();

        if (TryGetLocalPoint(eventData, out Vector2 local))
        {
            slot.grabOffset = item.anchoredPosition - local;
        }
    }

    /// <summary>
    /// 床のアイテムのドラッグ中：指に合わせて動かす（床より下や枠の外には出さない）
    /// </summary>
    public void OnDragFloorItem(int index, PointerEventData eventData)
    {
        if (index != draggingIndex) return;

        BarrelSlot slot = GetFloorSlot(index);
        if (slot == null || !TryGetLocalPoint(eventData, out Vector2 local)) return;

        slot.floorItem.anchoredPosition = ClampToArea(slot, local + slot.grabOffset);
    }

    /// <summary>
    /// 床のアイテムのドラッグ終了：正しい向きで穴に重なっていれば刺さる、そうでなければ床に落ちる
    /// </summary>
    public void OnEndDragFloorItem(int index, PointerEventData eventData)
    {
        if (index != draggingIndex) return;
        draggingIndex = -1;

        BarrelSlot slot = GetFloorSlot(index);
        if (slot == null) return;

        if (slot.step == 0 && IsOverHole(slot))
        {
            Stick(slot);
            return;
        }

        Fall(slot);
    }

    // ----
    // 床にある（操作できる）アイテム。全部刺さった後は操作できない
    // ----
    private BarrelSlot GetFloorSlot(int index)
    {
        if (isSolved || slots == null || index < 0 || index >= slots.Length) return null;

        BarrelSlot slot = slots[index];
        if (slot == null || slot.floorItem == null || slot.state != STATE_FLOOR) return null;
        return slot;
    }

    // ----
    // 画面の座標を floorArea の中の座標にする
    // ----
    private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 local)
    {
        local = Vector2.zero;
        if (floorArea == null) return false;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            floorArea, eventData.position, eventData.pressEventCamera, out local);
    }

    // ----
    // 今の向きでの、アイテムの縦・横の半分の大きさ（90 度・270 度なら縦横が入れ替わる）
    // ----
    private static Vector2 GetHalfExtents(BarrelSlot slot)
    {
        RectTransform item = slot.floorItem;
        Vector2 size = Vector2.Scale(item.rect.size, item.localScale);
        if (slot.step % 2 == 1) size = new Vector2(size.y, size.x);
        return size * 0.5f;
    }

    // ----
    // 床に乗っているときの中心の高さ
    // ----
    private float GetRestY(BarrelSlot slot)
    {
        return floorY + GetHalfExtents(slot).y;
    }

    // ----
    // 床より下・枠の外に出ないようにする
    // ----
    private Vector2 ClampToArea(BarrelSlot slot, Vector2 position)
    {
        Vector2 half = GetHalfExtents(slot);
        float minY = floorY + half.y;
        position.y = Mathf.Max(position.y, minY);

        if (floorArea != null)
        {
            Rect area = floorArea.rect;
            position.x = Mathf.Clamp(position.x, area.xMin + half.x, Mathf.Max(area.xMin + half.x, area.xMax - half.x));
            position.y = Mathf.Min(position.y, Mathf.Max(minY, area.yMax - half.y));
        }
        return position;
    }

    // ----
    // アイテムの画像が穴に重なっているか（穴の範囲をアイテムの向きに合わせて調べる）
    // ----
    private bool IsOverHole(BarrelSlot slot)
    {
        if (slot.hole == null) return false;

        RectTransform item = slot.floorItem;
        Rect itemRect = item.rect;
        Rect holeRect = slot.hole.rect;

        // 穴の四隅と中心のどれかが、アイテムの画像（おまけ込み）の中に入っていれば重なっているとみなす
        Rect expanded = new Rect(
            itemRect.xMin - snapMargin, itemRect.yMin - snapMargin,
            itemRect.width + snapMargin * 2f, itemRect.height + snapMargin * 2f);

        Vector2[] points =
        {
            holeRect.center,
            new Vector2(holeRect.xMin, holeRect.yMin),
            new Vector2(holeRect.xMin, holeRect.yMax),
            new Vector2(holeRect.xMax, holeRect.yMin),
            new Vector2(holeRect.xMax, holeRect.yMax),
        };

        foreach (var point in points)
        {
            Vector3 world = slot.hole.TransformPoint(point);
            Vector2 local = item.InverseTransformPoint(world);
            if (expanded.Contains(local)) return true;
        }
        return false;
    }

    // ----
    // 刺さる：床の画像を消して、刺さった画像をポヨンと出す（部屋の樽にも表示）。全部刺さったら正解
    // ----
    private void Stick(BarrelSlot slot)
    {
        slot.state = STATE_SET;
        slot.floorItem.DOKill();
        slot.floorItem.gameObject.SetActive(false);

        if (slot.setObject != null)
        {
            Transform setTransform = slot.setObject.transform;
            slot.setObject.SetActive(true);
            setTransform.DOKill();
            setTransform.localScale = Vector3.one * 0.85f;
            setTransform.DOScale(Vector3.one, 0.2f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(slot.setObject);
        }

        // 部屋の樽にも刺さった状態を表示する
        if (slot.roomSetObject != null) slot.roomSetObject.SetActive(true);

        if (AreAllSet())
        {
            OnSolved();
            return;
        }

        PlayBarrelPop();
    }

    // ----
    // 床に落ちて、ポンポンと跳ねる（向きはそのまま）。高いところからほど時間をかけて落ちる
    // ----
    private void Fall(BarrelSlot slot)
    {
        RectTransform item = slot.floorItem;
        float restY = GetRestY(slot);
        float height = item.anchoredPosition.y - restY;

        item.DOKill();
        if (height <= 0.5f)
        {
            item.anchoredPosition = new Vector2(item.anchoredPosition.x, restY);
            return;
        }

        float duration = Mathf.Sqrt(2f * height / Mathf.Max(1f, fallGravity));
        var sequence = DOTween.Sequence();
        sequence.Append(item.DOAnchorPosY(restY, duration).SetEase(Ease.InQuad));

        if (fallBounceHeights != null)
        {
            foreach (var bounce in fallBounceHeights)
            {
                if (bounce <= 0f) continue;
                float half = fallBounceDuration * 0.5f;
                sequence.Append(item.DOAnchorPosY(restY + bounce, half).SetEase(Ease.OutQuad));
                sequence.Append(item.DOAnchorPosY(restY, half).SetEase(Ease.InQuad));
            }
        }

        sequence.SetUpdate(true).SetLink(item.gameObject).SetTarget(item);
    }

    // ================================================
    // 樽の動き
    // ================================================
    // ----
    // 刺さったとき：樽ごと少しポヨンと拡大縮小する
    // ----
    private void PlayBarrelPop()
    {
        if (barrelTarget == null) return;

        barrelTarget.DOKill();
        barrelTarget.localScale = Vector3.one;
        barrelTarget.localRotation = Quaternion.identity;
        barrelTarget.DOPunchScale(Vector3.one * stickPopScale, stickPopDuration, 6, 0.5f)
            .SetUpdate(true)
            .SetLink(barrelTarget.gameObject)
            .OnComplete(() => barrelTarget.localScale = Vector3.one);
    }

    // ----
    // 全部刺さったとき：樽ごと左右にカタカタ揺らし続ける（パネルを閉じるまで。Pivot を中心に傾く）
    // ----
    private void PlayBarrelShake()
    {
        if (barrelTarget == null) return;

        barrelTarget.DOKill();
        barrelTarget.localScale = Vector3.one;
        barrelTarget.localRotation = Quaternion.Euler(0f, 0f, solvedShakeAngle);

        DOTween.Sequence()
            .Append(barrelTarget.DOLocalRotate(new Vector3(0f, 0f, -solvedShakeAngle), solvedShakeInterval).SetEase(Ease.Linear))
            .Append(barrelTarget.DOLocalRotate(new Vector3(0f, 0f, solvedShakeAngle), solvedShakeInterval).SetEase(Ease.Linear))
            .SetLoops(-1)
            .SetUpdate(true)
            .SetLink(barrelTarget.gameObject)
            .SetTarget(barrelTarget);
    }

    // ----
    // 樽の動きを止めて元に戻す
    // ----
    private void StopBarrelMotion()
    {
        if (barrelTarget == null) return;

        barrelTarget.DOKill();
        barrelTarget.localScale = Vector3.one;
        barrelTarget.localRotation = Quaternion.identity;
    }

    private bool AreAllSet()
    {
        if (slots == null || slots.Length == 0) return false;

        foreach (var slot in slots)
        {
            if (slot == null) continue;
            if (slot.state != STATE_SET) return false;
        }
        return true;
    }

    // ----
    // 全部刺さったときの処理（これ以降、パネルの中は操作できない）
    // ----
    private void OnSolved()
    {
        isSolved = true;
        SetActiveAll(hideObjectsOnSolved, false);
        SetActiveAll(showObjectsOnSolved, true);
        ShowMessage(solvedMessage);
        PlayBarrelShake();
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
    // オブジェクトが飛ぶ（ToasterGimmickUI と同じ動き）
    // ================================================
    // ----
    // 樽の中の人形を消して別の人形を出し、指定したオブジェクト（樽）を飛ばして、着地点で跳ねさせる
    // ----
    private void Launch()
    {
        SetActiveAll(hideObjectsOnLaunch, false);
        SetActiveAll(showObjectsOnLaunch, true);

        if (launchObject == null)
        {
            UnblockInput();
            return;
        }

        // ほかのオブジェクトより手前を飛ぶように、指定した親の子にする（見た目の位置はそのまま）
        if (flightParent != null)
        {
            launchObject.SetParent(flightParent, true);
            launchObject.SetAsLastSibling();
        }

        launchObject.gameObject.SetActive(true);
        launchObject.DOKill();

        // 転がす樽が指定されていれば転がす（空なら何もしない）
        RollBarrel();

        var sequence = DOTween.Sequence();
        sequence.Append(launchObject.DOJumpAnchorPos(landingPosition, launchJumpPower, 1, launchDuration).SetEase(Ease.Linear));

        // 飛んでいる間に回して、着地したときに指定の角度にする
        if (useLandingAngle)
        {
            sequence.Insert(0f, launchObject.DOLocalRotate(new Vector3(0f, 0f, landingAngle), launchDuration).SetEase(Ease.OutQuad));
        }

        if (bounceHeights != null)
        {
            foreach (var height in bounceHeights)
            {
                if (height <= 0f) continue;
                sequence.Append(launchObject.DOJumpAnchorPos(landingPosition, height, 1, bounceDuration).SetEase(Ease.Linear));
            }
        }
        // 着地して跳ね終わったら、クリックできるように戻す
        sequence.OnComplete(UnblockInput);
        sequence.OnKill(UnblockInput);
        sequence.SetLink(launchObject.gameObject);
    }

    // ----
    // 部屋の樽を、下の端の角を支点にして倒し、地面まで落としてバウンドさせる
    // ----
    private void RollBarrel()
    {
        if (rollTarget == null) return;

        rollTarget.DOKill();

        Vector2 startPosition = rollTarget.anchoredPosition;
        Quaternion startRotation = rollTarget.localRotation;
        // 支点（親の中の座標で、Pivot からのずれ）
        Vector2 corner = startRotation * Vector2.Scale(rollCorner, rollTarget.localScale);

        DOVirtual.Float(0f, 1f, rollDuration, t =>
            {
                if (rollTarget == null) return;

                Quaternion rotation = Quaternion.Euler(0f, 0f, rollAngle * t);
                // 支点を中心に回した分だけ Pivot の位置をずらし、さらに落ちる分を足す
                Vector2 pivotFromCorner = -corner;
                Vector2 rotated = rotation * pivotFromCorner;
                rollTarget.anchoredPosition = startPosition + corner + rotated + rollOffset * t;
                rollTarget.localRotation = rotation * startRotation;
            })
            .SetDelay(rollDelay)
            .SetEase(Ease.OutBounce)
            .SetLink(rollTarget.gameObject)
            .SetTarget(rollTarget);
    }

    // ----
    // クリックを止める板を消す
    // ----
    private void UnblockInput()
    {
        if (launchInputBlocker != null) launchInputBlocker.SetActive(false);
    }

    // ================================================
    // 表示・非表示
    // ================================================
    /// <summary>
    /// パネルを開く（暗い背景をフェードイン、メインパネルをポヨンと拡大）
    /// </summary>
    public void OpenPanel()
    {
        isOpening = true;
        gameObject.SetActive(true);
        isOpening = false;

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
    /// パネルを閉じる（縮小＋フェードアウト）。全部刺さった後に閉じたら、少し待って人形を飛び出させる
    /// </summary>
    public void ClosePanel()
    {
        draggingIndex = -1;
        SettleFloorItems();

        if (isSolved && !hasLaunched && launchObject != null)
        {
            hasLaunched = true;

            // 飛び出すまでの間は、画面のクリックを止める
            if (launchInputBlocker != null) launchInputBlocker.SetActive(true);

            DOVirtual.DelayedCall(launchDelay, Launch)
                .SetLink(launchObject.gameObject);
        }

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

    // ----
    // 閉じるときに、床のアイテムを回り終わった向き・床の上に置き直す（次に開いたときにずれないように）
    // ----
    private void SettleFloorItems()
    {
        if (slots == null) return;

        foreach (var slot in slots)
        {
            if (slot == null || slot.floorItem == null || slot.state != STATE_FLOOR) continue;

            slot.floorItem.DOKill();
            slot.floorItem.localRotation = Quaternion.Euler(0f, 0f, slot.angle);
            slot.floorItem.anchoredPosition = new Vector2(slot.floorItem.anchoredPosition.x, GetRestY(slot));
        }
    }

    /// <summary>
    /// 即時非表示
    /// </summary>
    public void HideImmediate()
    {
        HideMessageImmediate();
        StopBarrelMotion();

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
    private void Update()
    {
        if (canCloseMessage && Input.GetMouseButtonDown(0))
        {
            HideMessage();
        }
    }

    /// <summary>
    /// パネル内にメッセージをポヨンと出す（画面のどこかをクリックすると消える）
    /// </summary>
    public void ShowMessage(string text)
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
