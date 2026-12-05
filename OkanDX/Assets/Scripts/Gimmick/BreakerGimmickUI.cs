using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// ブレーカーのギミックパネル（エピソード8）。
/// 6 つのスイッチをクリックで上下に切り替え、正解の並びにしてからレバーを下げると正解。
/// 正解でなければレバーは下まで行って上に戻る。正解するとパネル内にメッセージを出し、指定したオブジェクトを切り替える。
/// </summary>
public class BreakerGimmickUI : MonoBehaviour
{
    [System.Serializable]
    public class BreakerSwitch
    {
        [Tooltip("クリックを受けるボタン（スイッチの土台）")]
        public Button button;

        [Tooltip("上になっているときに表示するもの")]
        public GameObject upObject;

        [Tooltip("下になっているときに表示するもの")]
        public GameObject downObject;

        [Tooltip("正解のとき、このスイッチは上か（ON: 上 / OFF: 下）")]
        public bool correctIsUp = true;

        [System.NonSerialized] public bool isUp = true;
    }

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

    [Header("■ スイッチ")]
    [Tooltip("クリックで上下を切り替えるスイッチ（最初はすべて上）")]
    [SerializeField] private BreakerSwitch[] switches;

    [Tooltip("スイッチを押したときに縮む大きさ")]
    [SerializeField] private float switchPressScale = 0.92f;

    [Header("■ レバー")]
    [SerializeField] private Button leverButton;

    [Tooltip("上下に動かす画像（空ならボタン自身を動かす）")]
    [SerializeField] private RectTransform leverTarget;

    [Tooltip("上の位置（Y）")]
    [SerializeField] private float leverUpY = 96f;

    [Tooltip("下の位置（Y）")]
    [SerializeField] private float leverDownY = -89f;

    [Tooltip("下がるのにかける時間（秒）")]
    [SerializeField] private float leverDownDuration = 0.15f;

    [Tooltip("不正解のとき、下で待つ時間（秒）")]
    [SerializeField] private float leverWaitDuration = 0.3f;

    [Tooltip("不正解のとき、上に戻るのにかける時間（秒）")]
    [SerializeField] private float leverUpDuration = 0.3f;

    [Header("■ 正解したとき")]
    [Tooltip("パネル内に出すメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "電気がついた！";

    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnSolved;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnSolved;

    [Tooltip("正解した後にブレーカーをクリックしたときのメッセージ（パネルは開かない）")]
    [TextArea(2, 5)]
    [SerializeField] private string afterSolvedClickMessage = "電気はついている";

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    private bool isSolved = false;
    private bool isLeverMoving = false;
    private bool canCloseMessage = false;
    private bool isOpening = false;
    private Tween leverTween;

    /// <summary>正解したか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        SetupSwitches();
        SetupLever();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (leverTween != null) leverTween.Kill();
    }

    // ================================================
    // スイッチ
    // ================================================
    private void SetupSwitches()
    {
        if (switches == null) return;

        foreach (var sw in switches)
        {
            if (sw == null) continue;
            sw.isUp = true;
            ApplySwitch(sw);

            if (sw.button == null) continue;
            BreakerSwitch target = sw;
            sw.button.onClick.AddListener(() => ToggleSwitch(target));
        }
    }

    // ----
    // スイッチの上下を切り替える（正解した後は動かない）
    // ----
    private void ToggleSwitch(BreakerSwitch sw)
    {
        if (isSolved || isLeverMoving) return;

        sw.isUp = !sw.isUp;
        ApplySwitch(sw);

        Transform t = sw.button.transform;
        t.DOKill();
        t.localScale = Vector3.one * switchPressScale;
        t.DOScale(Vector3.one, 0.15f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(t.gameObject);
    }

    private static void ApplySwitch(BreakerSwitch sw)
    {
        if (sw.upObject != null) sw.upObject.SetActive(sw.isUp);
        if (sw.downObject != null) sw.downObject.SetActive(!sw.isUp);
    }

    // ----
    // 全部のスイッチが正解の向きか
    // ----
    private bool AreSwitchesCorrect()
    {
        if (switches == null || switches.Length == 0) return false;

        foreach (var sw in switches)
        {
            if (sw == null) continue;
            if (sw.isUp != sw.correctIsUp) return false;
        }
        return true;
    }

    // ================================================
    // レバー
    // ================================================
    private void SetupLever()
    {
        if (leverButton == null) return;
        if (leverTarget == null) leverTarget = (RectTransform)leverButton.transform;

        leverButton.onClick.AddListener(OnClickLever);
    }

    // ----
    // レバーを下げる。スイッチが正解なら下で止まって正解、不正解なら上に戻る
    // ----
    private void OnClickLever()
    {
        if (isSolved || isLeverMoving || leverTarget == null) return;

        isLeverMoving = true;
        if (leverTween != null) leverTween.Kill();

        leverTween = leverTarget.DOAnchorPosY(leverDownY, leverDownDuration)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(leverTarget.gameObject)
            .OnComplete(() =>
            {
                if (AreSwitchesCorrect())
                {
                    isLeverMoving = false;
                    isSolved = true;
                    OnSolved();
                    return;
                }

                // 不正解：少し待ってから上に戻る
                leverTween = DOTween.Sequence()
                    .AppendInterval(leverWaitDuration)
                    .Append(leverTarget.DOAnchorPosY(leverUpY, leverUpDuration).SetEase(Ease.OutBack))
                    .SetUpdate(true)
                    .SetLink(leverTarget.gameObject)
                    .OnComplete(() => isLeverMoving = false);
            });
    }

    // ----
    // 正解したときの処理
    // ----
    private void OnSolved()
    {
        SetActiveAll(hideObjectsOnSolved, false);
        SetActiveAll(showObjectsOnSolved, true);
        ShowMessage(solvedMessage);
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
    // 表示・非表示
    // ================================================
    /// <summary>
    /// ブレーカーをクリックしたとき：正解前はパネルを開き、正解後はメッセージだけを出す
    /// </summary>
    public void OnClickBreaker()
    {
        if (isSolved)
        {
            if (!string.IsNullOrEmpty(afterSolvedClickMessage) && MessageUI.Instance != null)
            {
                MessageUI.Instance.ShowMessage(afterSolvedClickMessage);
            }
            return;
        }

        OpenPanel();
    }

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
