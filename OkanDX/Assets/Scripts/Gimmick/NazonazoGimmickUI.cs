using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// なぞなぞの本のギミックパネル（エピソード9）。
/// 部屋の本（Obj_Book）をクリックするとパネルが開き、なぞなぞを表示する。
/// 画面の文字キーで答えを入れて「けってい」を押すと答え合わせをする。正解したあとは入力できない。
/// </summary>
public class NazonazoGimmickUI : MonoBehaviour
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

    [Header("■ 文字キー")]
    [Tooltip("文字キーのボタン。子の Text に書いてある文字が入力される")]
    [SerializeField] private Button[] keyButtons;

    [Tooltip("最後の 1 文字を消すボタン")]
    [SerializeField] private Button deleteButton;

    [Tooltip("答え合わせをするボタン")]
    [SerializeField] private Button decideButton;

    [Tooltip("入力した文字を出す欄")]
    [SerializeField] private TMP_Text answerText;

    [Tooltip("入力できる最大の文字数")]
    [SerializeField] private int maxLength = 5;

    [Header("■ 答え")]
    [Tooltip("正解の言葉（どれか 1 つと同じなら正解）")]
    [SerializeField] private string[] correctAnswers = { "いちご" };

    [Tooltip("正解したときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "正解や！";

    [Tooltip("間違えたときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string wrongMessage = "ちゃうなぁ";

    [Tooltip("特別なツッコミを入れる間違い")]
    [SerializeField] private SpecialReply[] specialReplies;

    [Header("■ 正解したとき")]
    [Tooltip("正解したときに非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnSolved;

    [Tooltip("正解したときに表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnSolved;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    // ----
    // 特別なツッコミ 1 つ分の設定
    // ----
    [System.Serializable]
    public class SpecialReply
    {
        [Tooltip("入力された言葉")]
        public string answer;

        [Tooltip("出すメッセージ")]
        [TextArea(2, 5)]
        public string message;
    }

    private bool isOpening = false;
    private bool canCloseMessage = false;
    private bool isSolved = false;
    private string currentAnswer = "";

    /// <summary>正解したか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);
        if (deleteButton != null) deleteButton.onClick.AddListener(OnClickDelete);
        if (decideButton != null) decideButton.onClick.AddListener(OnClickDecide);
        SetupKeys();
        SetAnswer("");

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
    // 文字キーに、子の Text に書いてある文字を割り当てる
    // ----
    private void SetupKeys()
    {
        if (keyButtons == null) return;

        foreach (Button button in keyButtons)
        {
            if (button == null) continue;

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                Debug.LogWarning($"[NazonazoGimmickUI] {button.name} に文字がありません");
                continue;
            }

            string letter = label.text;
            button.onClick.AddListener(() => OnClickKey(letter));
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
    // 文字の入力と答え合わせ
    // ================================================
    private bool CanInput()
    {
        return !isSolved && (messageWindowObject == null || !messageWindowObject.activeSelf);
    }

    private void OnClickKey(string letter)
    {
        if (!CanInput() || currentAnswer.Length + letter.Length > maxLength) return;
        SetAnswer(currentAnswer + letter);
    }

    private void OnClickDelete()
    {
        if (!CanInput() || currentAnswer.Length == 0) return;
        SetAnswer(currentAnswer.Substring(0, currentAnswer.Length - 1));
    }

    private void OnClickDecide()
    {
        if (!CanInput() || currentAnswer.Length == 0) return;

        if (System.Array.IndexOf(correctAnswers, currentAnswer) >= 0)
        {
            isSolved = true;
            SetActiveAll(hideObjectsOnSolved, false);
            SetActiveAll(showObjectsOnSolved, true);
            ShowMessage(solvedMessage);
            return;
        }

        string reply = GetWrongReply(currentAnswer);
        SetAnswer("");
        ShowMessage(reply);
    }

    // ----
    // 間違えたときのメッセージ（特別なツッコミがあればそちら）
    // ----
    private string GetWrongReply(string answer)
    {
        if (specialReplies != null)
        {
            foreach (SpecialReply reply in specialReplies)
            {
                if (reply != null && reply.answer == answer) return reply.message;
            }
        }

        return wrongMessage;
    }

    private void SetAnswer(string answer)
    {
        currentAnswer = answer;
        if (answerText != null) answerText.text = answer;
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

        // 途中まで入れた文字は、閉じたら消す
        if (!isSolved) SetAnswer("");

        if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;

        if (mainPanelTransform != null)
        {
            mainPanelTransform.localScale = Vector3.zero;
            mainPanelTransform.gameObject.SetActive(false);
        }

        gameObject.SetActive(false);
    }

    // ================================================
    // パネル内のメッセージ（ClockGimmickUI と同じ動き）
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
