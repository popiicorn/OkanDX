using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// カセットテープのギミックパネル（エピソード10）。
/// えんぴつを選んでパネルを開き、窓をクリックすると右のリールにえんぴつが挿さる。
/// えんぴつをぐるぐるドラッグすると伸びたテープが巻き取られ、全部巻くと直る。
/// 最初に回した向きに巻ける（どちら向きでもよい）。逆に回すとゆるむ。巻いた量はパネルを閉じても残る。
/// </summary>
public class TapeRewindGimmickUI : MonoBehaviour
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

    [Header("■ アイテム")]
    [Tooltip("このアイテムを選んでいるときだけ巻ける（使っても消えない）")]
    [SerializeField] private string requiredItemID = "Item_1001";

    [Header("■ カセットの絵")]
    [Tooltip("クリックするとえんぴつが挿さる範囲（カセットの窓）")]
    [SerializeField] private RectTransform clickArea;

    [Tooltip("えんぴつで回すリール")]
    [SerializeField] private RectTransform reel;

    [Tooltip("回すリールに巻かれているテープ（巻くほど大きくなる）")]
    [SerializeField] private RectTransform tapeRoll;

    [Tooltip("伸びたテープの絵。多い順に登録する（巻くにつれて切り替わり、最後は全部消える）")]
    [SerializeField] private GameObject[] looseTapes;

    [Tooltip("リールに挿さったえんぴつ。Pivot の位置がリールの中心になる")]
    [SerializeField] private RectTransform insertedPencil;

    [Tooltip("マウスについてくるえんぴつ。Pivot の位置がマウスの先端になる")]
    [SerializeField] private Image cursorImage;

    [Header("■ 巻き方")]
    [Tooltip("全部巻くのに必要な回転数")]
    [SerializeField] private float requiredTurns = 6f;

    [Tooltip("リールの中心からこの距離までを押すと、つかんで回せる（UI 座標の単位）")]
    [SerializeField] private float grabRadius = 300f;

    [Tooltip("巻く前の、テープの大きさ")]
    [SerializeField] private float rollStartScale = 0.49f;

    [Tooltip("全部巻いたときの、テープの大きさ")]
    [SerializeField] private float rollEndScale = 0.85f;

    [Header("■ メッセージの文章")]
    [Tooltip("えんぴつを選ばずに窓をクリックしたとき")]
    [TextArea(2, 5)]
    [SerializeField] private string noItemMessage = "テープがのびてる。。。";

    [Tooltip("全部巻いたとき")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "テープがなおった！";

    [Header("■ 直ったあと、パネルを閉じたとき")]
    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnClosed;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnClosed;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    // ================================================
    // 内部状態
    // ================================================
    /// <summary>中心に近すぎて、回した角度が正しく取れない距離</summary>
    private const float MIN_TURN_DISTANCE = 15f;

    private float turnedAngle = 0f;      // 回した角度の合計（向きは符号で持つ）
    private float pencilStartAngle = 0f; // シーンに置いたえんぴつの角度
    private float lastMouseAngle = 0f;
    private bool hasMouseAngle = false;
    private bool isPencilInserted = false;
    private bool isTurning = false;
    private bool isSolved = false;
    private bool hasSwapped = false;
    private bool isOpening = false;
    private bool isCursorShown = false;
    private bool canCloseMessage = false;
    private Canvas rootCanvas;

    /// <summary>テープが直ったか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);
        if (insertedPencil != null) pencilStartAngle = insertedPencil.localEulerAngles.z;
        if (cursorImage != null)
        {
            cursorImage.raycastTarget = false;
            cursorImage.gameObject.SetActive(false);
        }

        Canvas canvas = GetComponentInParent<Canvas>(true);
        if (canvas != null) rootCanvas = canvas.rootCanvas;

        RefreshView();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDisable()
    {
        SetCursorShown(false);
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
    }

    // ================================================
    // 毎フレームの処理（カーソル・回す・メッセージ）
    // ================================================
    private void Update()
    {
        if (messageWindowObject != null && messageWindowObject.activeSelf)
        {
            SetCursorShown(false);
            if (canCloseMessage && Input.GetMouseButtonDown(0)) HideMessage();
            return;
        }

        bool isOnWindow = !isSolved && !isPencilInserted && clickArea != null &&
            RectTransformUtility.RectangleContainsScreenPoint(clickArea, Input.mousePosition, GetEventCamera());

        SetCursorShown(isOnWindow && IsPencilSelected());
        if (isCursorShown) FollowMouse();

        if (isOnWindow && Input.GetMouseButtonDown(0))
        {
            if (IsPencilSelected()) InsertPencil();
            else ShowMessage(noItemMessage);
        }

        if (isPencilInserted) UpdateTurning();
    }

    private bool IsPencilSelected()
    {
        Item selected = InventoryManager.Instance != null ? InventoryManager.Instance.SelectedItem : null;
        return selected != null && selected.id == requiredItemID;
    }

    private Camera GetEventCamera()
    {
        if (rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
        return rootCanvas.worldCamera;
    }

    // ================================================
    // カーソル
    // ================================================
    private void SetCursorShown(bool shown)
    {
        if (cursorImage == null || isCursorShown == shown) return;

        isCursorShown = shown;
        cursorImage.gameObject.SetActive(shown);
        Cursor.visible = !shown;
    }

    private void FollowMouse()
    {
        RectTransform parent = cursorImage.rectTransform.parent as RectTransform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Input.mousePosition, GetEventCamera(), out Vector2 local))
        {
            cursorImage.rectTransform.localPosition = local;
        }
    }

    // ================================================
    // テープを巻く
    // ================================================
    private void InsertPencil()
    {
        isPencilInserted = true;
        SetCursorShown(false);
        RefreshView();
    }

    // ----
    // リールの中心から見たマウスの角度の変化を、回した角度として足す
    // ----
    private void UpdateTurning()
    {
        RectTransform center = reel.parent as RectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(center, Input.mousePosition, GetEventCamera(), out Vector2 local)) return;
        Vector2 fromReel = local - (Vector2)reel.localPosition;

        if (Input.GetMouseButtonDown(0))
        {
            isTurning = fromReel.magnitude <= grabRadius;
            hasMouseAngle = false;
        }
        if (!Input.GetMouseButton(0)) isTurning = false;
        if (!isTurning) return;

        // 中心を通るときは向きが急に変わるので数えない
        if (fromReel.magnitude < MIN_TURN_DISTANCE)
        {
            hasMouseAngle = false;
            return;
        }

        float mouseAngle = Mathf.Atan2(fromReel.y, fromReel.x) * Mathf.Rad2Deg;
        if (hasMouseAngle) Turn(Mathf.DeltaAngle(lastMouseAngle, mouseAngle));
        lastMouseAngle = mouseAngle;
        hasMouseAngle = true;
    }

    private void Turn(float deltaAngle)
    {
        if (isSolved) return;

        turnedAngle += deltaAngle;
        if (GetProgress() >= 1f)
        {
            Solve();
            return;
        }
        RefreshView();
    }

    // ----
    // 巻いた割合（0 = まったく巻いていない、1 = 全部巻いた）
    // ----
    private float GetProgress()
    {
        return Mathf.Clamp01(Mathf.Abs(turnedAngle) / (Mathf.Max(0.1f, requiredTurns) * 360f));
    }

    // ----
    // 巻いた量に合わせて、リール・テープ・えんぴつの見た目を変える
    // ----
    private void RefreshView()
    {
        float progress = GetProgress();

        if (reel != null) reel.localRotation = Quaternion.Euler(0f, 0f, turnedAngle);
        if (tapeRoll != null)
        {
            tapeRoll.localRotation = Quaternion.Euler(0f, 0f, turnedAngle);
            tapeRoll.localScale = Vector3.one * Mathf.Lerp(rollStartScale, rollEndScale, progress);
        }
        if (insertedPencil != null)
        {
            insertedPencil.localRotation = Quaternion.Euler(0f, 0f, pencilStartAngle + turnedAngle);
            insertedPencil.gameObject.SetActive(isPencilInserted);
        }

        if (looseTapes == null) return;
        int shownIndex = isSolved ? looseTapes.Length : Mathf.FloorToInt(progress * looseTapes.Length);
        for (int i = 0; i < looseTapes.Length; i++)
        {
            if (looseTapes[i] != null) looseTapes[i].SetActive(i == shownIndex);
        }
    }

    private void Solve()
    {
        isSolved = true;
        isTurning = false;
        isPencilInserted = false;
        RefreshView();
        ShowMessage(solvedMessage);
    }

    // ----
    // 直ったあとの部屋の表示に切り替える（1 回だけ）
    // ----
    private void SwapObjects()
    {
        hasSwapped = true;

        if (hideObjectsOnClosed != null)
        {
            foreach (GameObject obj in hideObjectsOnClosed)
            {
                if (obj != null) obj.SetActive(false);
            }
        }

        if (showObjectsOnClosed != null)
        {
            foreach (GameObject obj in showObjectsOnClosed)
            {
                if (obj != null) obj.SetActive(true);
            }
        }
    }

    // ================================================
    // パネルの開閉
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
    /// パネルを閉じる（縮小＋フェードアウト）
    /// </summary>
    public void ClosePanel()
    {
        // 直ったあとに初めて閉じたときは、部屋の表示を切り替える
        if (isSolved && !hasSwapped) SwapObjects();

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
    /// 即時非表示（えんぴつは抜ける。巻いた量はそのまま残る）
    /// </summary>
    public void HideImmediate()
    {
        HideMessageImmediate();

        isTurning = false;
        isPencilInserted = false;
        RefreshView();

        if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;

        if (mainPanelTransform != null)
        {
            mainPanelTransform.localScale = Vector3.zero;
            mainPanelTransform.gameObject.SetActive(false);
        }

        gameObject.SetActive(false);
    }

    // ================================================
    // パネル内のメッセージ（StationMapGimmickUI と同じ動き）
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
