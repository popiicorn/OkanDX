using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// 時計のギミックパネル（エピソード9）。
/// 部屋の時計（Obj_Clock）をクリックするとパネルが開き、時計の絵を表示する。
/// 針をクリックすると決まった角度ずつ回り、全部の針が正解の角度になるとメッセージを出す。それ以降は回らない。
/// </summary>
public class ClockGimmickUI : MonoBehaviour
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

    [Header("■ 時計の針")]
    [Tooltip("クリックで回る針と、正解の角度（回転 Z）。シーンに置いた角度から始まる")]
    [SerializeField] private ClockHand[] hands;

    [Tooltip("クリックしたときに回る角度（マイナスで時計回り）")]
    [SerializeField] private float rotateStep = -30f;

    [Tooltip("回るのにかける時間（秒）")]
    [SerializeField] private float rotateDuration = 0.15f;

    [Header("■ 正解したとき")]
    [Tooltip("正解したときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "そうそう！この時間！";

    [Tooltip("正解したときに非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnSolved;

    [Tooltip("正解したときに表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnSolved;

    [Header("■ 正解してパネルを閉じたとき（しゃもじが落ちる）")]
    [Tooltip("非表示にするオブジェクト（揺れている振り子など）")]
    [SerializeField] private GameObject[] hideObjectsOnClose;

    [Tooltip("表示して落とすオブジェクト（シーンに置いた位置から落ちる）")]
    [SerializeField] private RectTransform dropObject;

    [Tooltip("落ちる先の高さ（anchoredPosition の Y）")]
    [SerializeField] private float dropLandingY = 20f;

    [Tooltip("落ちるのにかける時間（秒）")]
    [SerializeField] private float dropDuration = 0.45f;

    [Tooltip("ON: 落ちる間に、下の角度へ回す")]
    [SerializeField] private bool useDropAngle = true;

    [Tooltip("落ちたときの角度（回転 Z）")]
    [SerializeField] private float dropAngle = 0f;

    [Tooltip("着地したあと、跳ねて横に進む距離（プラスで右）")]
    [SerializeField] private float bounceDistanceX = 150f;

    [Tooltip("跳ねる高さ")]
    [SerializeField] private float bounceHeight = 60f;

    [Tooltip("跳ねるのにかける時間（秒）")]
    [SerializeField] private float bounceDuration = 0.4f;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    // ----
    // 針 1 本分の設定
    // ----
    [System.Serializable]
    public class ClockHand
    {
        [Tooltip("針の画像（Pivot を回る中心に合わせる）")]
        public RectTransform hand;

        [Tooltip("正解の角度（回転 Z）")]
        public float correctAngle;

        [System.NonSerialized] public float currentAngle;
        [System.NonSerialized] public bool isRotating;
    }

    private bool isOpening = false;
    private bool canCloseMessage = false;
    private bool isSolved = false;
    private bool hasDropped = false;

    /// <summary>正解したか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        SetupHands();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (hands != null)
        {
            foreach (ClockHand h in hands)
            {
                if (h != null && h.hand != null) h.hand.DOKill();
            }
        }
    }

    // ----
    // 針の今の角度を覚えて、クリックを受け取れるようにする
    // ----
    private void SetupHands()
    {
        if (hands == null) return;

        foreach (ClockHand h in hands)
        {
            if (h == null || h.hand == null) continue;

            h.currentAngle = h.hand.localEulerAngles.z;

            Image image = h.hand.GetComponent<Image>();
            if (image != null) image.raycastTarget = true;

            EventTrigger trigger = h.hand.GetComponent<EventTrigger>();
            if (trigger == null) trigger = h.hand.gameObject.AddComponent<EventTrigger>();

            ClockHand target = h;
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => OnClickHand(target));
            trigger.triggers.Add(entry);
        }
    }

    private void Update()
    {
        if (canCloseMessage && Input.GetMouseButtonDown(0))
        {
            HideMessage();
        }
    }

    // ================================================
    // 針を回す
    // ================================================
    // ----
    // 針をクリック：決まった角度だけ回す。回り終わったら正解か調べる
    // ----
    private void OnClickHand(ClockHand h)
    {
        if (isSolved || h.isRotating) return;
        if (messageWindowObject != null && messageWindowObject.activeSelf) return;

        h.isRotating = true;
        h.currentAngle = Mathf.Repeat(h.currentAngle + rotateStep, 360f);

        h.hand.DOKill();
        h.hand.DOLocalRotate(new Vector3(0f, 0f, h.currentAngle), rotateDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(h.hand.gameObject)
            .OnComplete(() =>
            {
                h.isRotating = false;
                CheckSolved();
            });
    }

    // ----
    // 全部の針が正解の角度なら正解
    // ----
    private void CheckSolved()
    {
        if (isSolved || hands == null) return;

        foreach (ClockHand h in hands)
        {
            if (h == null || h.hand == null) continue;
            if (h.isRotating) return;
            if (Mathf.Abs(Mathf.DeltaAngle(h.currentAngle, h.correctAngle)) >= 1f) return;
        }

        isSolved = true;
        SetActiveAll(hideObjectsOnSolved, false);
        SetActiveAll(showObjectsOnSolved, true);
        ShowMessage(solvedMessage);
    }

    // ================================================
    // しゃもじを落とす
    // ================================================
    // ----
    // 振り子を消してしゃもじを出し、真下に落として、着地したら横に 1 回跳ねる
    // ----
    private void Drop()
    {
        hasDropped = true;

        SetActiveAll(hideObjectsOnClose, false);
        if (dropObject == null) return;

        dropObject.DOKill();
        dropObject.gameObject.SetActive(true);

        Vector2 start = dropObject.anchoredPosition;
        Vector2 landing = new Vector2(start.x, dropLandingY);
        Vector2 end = landing + new Vector2(bounceDistanceX, 0f);

        Sequence seq = DOTween.Sequence()
            .AppendInterval(hideDuration)
            .Append(dropObject.DOAnchorPosY(landing.y, dropDuration).SetEase(Ease.InQuad));
        if (useDropAngle)
        {
            seq.Join(dropObject.DOLocalRotate(new Vector3(0f, 0f, dropAngle), dropDuration).SetEase(Ease.OutQuad));
        }
        if (bounceHeight > 0f || !Mathf.Approximately(bounceDistanceX, 0f))
        {
            seq.Append(dropObject.DOJumpAnchorPos(end, bounceHeight, 1, bounceDuration));
        }
        seq.SetLink(dropObject.gameObject);
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;
        foreach (GameObject obj in objects)
        {
            if (obj != null) obj.SetActive(active);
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

        // 回っている途中で閉じた場合に備えて、開いたときにも正解か調べる
        CheckSolved();
    }

    /// <summary>
    /// パネルを閉じる（縮小＋フェードアウト）
    /// </summary>
    public void ClosePanel()
    {
        // 正解した後に初めて閉じたときは、しゃもじを落とす
        if (isSolved && !hasDropped) Drop();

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
        HideMessageImmediate();

        // 回っている途中で閉じたら、回り終わった角度にしておく
        // （正解の判定は、次にパネルを開いたときに行う）
        if (hands != null)
        {
            foreach (ClockHand h in hands)
            {
                if (h == null || h.hand == null || !h.isRotating) continue;
                h.hand.DOKill();
                h.hand.localRotation = Quaternion.Euler(0f, 0f, h.currentAngle);
                h.isRotating = false;
            }
        }

        if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;

        if (mainPanelTransform != null)
        {
            mainPanelTransform.localScale = Vector3.zero;
            mainPanelTransform.gameObject.SetActive(false);
        }

        gameObject.SetActive(false);
    }

    // ================================================
    // パネル内のメッセージ（GoldfishGimmickUI と同じ動き）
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
