using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// 炊飯器の予約タイマーのギミックパネル（エピソード8）。
/// 「分」「秒」を ▲▼ で 1 ずつ合わせて「炊く」を押す。正解ならパネル内にメッセージを出し、
/// パネルを閉じるとタイマーの吹き出しが出てカウントダウン（早回し）を始め、0 になったら表示を切り替える。
/// </summary>
public class RiceCookerGimmickUI : MonoBehaviour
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

    [Header("■ 時間の表示と操作")]
    [SerializeField] private TMP_Text minuteText;
    [SerializeField] private TMP_Text secondText;
    [SerializeField] private Button minuteUpButton;
    [SerializeField] private Button minuteDownButton;
    [SerializeField] private Button secondUpButton;
    [SerializeField] private Button secondDownButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private Button goButton;

    [Tooltip("ボタンを押したときに縮む大きさ")]
    [SerializeField] private float buttonPressScale = 0.9f;

    [Header("■ 正解")]
    [SerializeField] private int correctMinute = 46;
    [SerializeField] private int correctSecond = 49;

    [Tooltip("正解したときにパネル内に出すメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "予約をセットした！";

    [Tooltip("違う時間で「炊く」を押したときにパネル内に出すメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string wrongMessage = "この時間やと美味しく炊くことができへん";

    [Header("■ パネル内のメッセージ")]
    [Tooltip("メッセージウィンドウのルート（最初は非表示にしておく）")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    [Header("■ 正解後にパネルを閉じたら、タイマーのカウントダウン")]
    [Tooltip("カウントダウン中に表示する吹き出し")]
    [SerializeField] private GameObject timerWindow;

    [Tooltip("残り時間を表示するテキスト")]
    [SerializeField] private TMP_Text timerText;

    [Tooltip("0 になるまでにかける実際の秒数（早回し）")]
    [SerializeField] private float countdownRealSeconds = 47f;

    [Tooltip("0 になったら非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnFinish;

    [Tooltip("0 になったら表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnFinish;

    // 分・秒とも 00〜59
    private const int MAX_VALUE = 60;

    private int minute = 0;
    private int second = 0;
    private bool isSolved = false;
    private bool hasStartedCountdown = false;
    private bool canCloseMessage = false;
    private bool isOpening = false;
    private Tween countdownTween;

    /// <summary>正解したか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        AddButton(minuteUpButton, () => ChangeMinute(1));
        AddButton(minuteDownButton, () => ChangeMinute(-1));
        AddButton(secondUpButton, () => ChangeSecond(1));
        AddButton(secondDownButton, () => ChangeSecond(-1));
        AddButton(resetButton, ResetTime);
        AddButton(goButton, OnClickGo);

        UpdateTimeText();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (countdownTween != null) countdownTween.Kill();
    }

    // ----
    // ボタンにクリック処理と、押したときにポヨンとする演出を登録する
    // ----
    private void AddButton(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;

        button.onClick.AddListener(() =>
        {
            Transform t = button.transform;
            t.DOKill();
            t.localScale = Vector3.one * buttonPressScale;
            t.DOScale(Vector3.one, 0.15f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(button.gameObject);
            action();
        });
    }

    // ================================================
    // 時間の操作
    // ================================================
    private void ChangeMinute(int delta)
    {
        if (isSolved) return;
        minute = (minute + delta + MAX_VALUE) % MAX_VALUE;
        UpdateTimeText();
    }

    private void ChangeSecond(int delta)
    {
        if (isSolved) return;
        second = (second + delta + MAX_VALUE) % MAX_VALUE;
        UpdateTimeText();
    }

    private void ResetTime()
    {
        if (isSolved) return;
        minute = 0;
        second = 0;
        UpdateTimeText();
    }

    private void UpdateTimeText()
    {
        if (minuteText != null) minuteText.text = minute.ToString("00");
        if (secondText != null) secondText.text = second.ToString("00");
    }

    // ----
    // 「炊く」を押したとき：正解ならメッセージを出して固定、違えば別のメッセージ
    // ----
    private void OnClickGo()
    {
        if (isSolved) return;

        if (minute == correctMinute && second == correctSecond)
        {
            isSolved = true;
            ShowMessage(solvedMessage);
        }
        else
        {
            ShowMessage(wrongMessage);
        }
    }

    // ================================================
    // 表示・非表示
    // ================================================
    /// <summary>
    /// 炊飯器をクリックしたとき：正解前はパネルを開く。正解後は何もしない（押した演出だけ）
    /// </summary>
    public void OnClickRiceCooker()
    {
        if (isSolved) return;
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
        UpdateTimeText();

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
    /// パネルを閉じる。正解した後に閉じたら、タイマーのカウントダウンを始める
    /// </summary>
    public void ClosePanel()
    {
        if (isSolved && !hasStartedCountdown) StartCountdown();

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
    // タイマーのカウントダウン（早回し）
    // ================================================
    private void StartCountdown()
    {
        hasStartedCountdown = true;

        int totalSeconds = correctMinute * 60 + correctSecond;
        if (timerWindow != null) timerWindow.SetActive(true);
        SetTimerText(totalSeconds);

        float remaining = totalSeconds;
        countdownTween = DOTween.To(() => remaining, value =>
            {
                remaining = value;
                SetTimerText(Mathf.CeilToInt(value));
            }, 0f, Mathf.Max(0.01f, countdownRealSeconds))
            .SetEase(Ease.Linear)
            .SetLink(timerWindow != null ? timerWindow : gameObject)
            .OnComplete(FinishCountdown);
    }

    private void SetTimerText(int totalSeconds)
    {
        if (timerText == null) return;
        timerText.text = $"{totalSeconds / 60:00}分{totalSeconds % 60:00}秒";
    }

    // ----
    // 0 になったら吹き出しを消して、表示を切り替える
    // ----
    private void FinishCountdown()
    {
        if (timerWindow != null) timerWindow.SetActive(false);
        SetActiveAll(hideObjectsOnFinish, false);
        SetActiveAll(showObjectsOnFinish, true);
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
