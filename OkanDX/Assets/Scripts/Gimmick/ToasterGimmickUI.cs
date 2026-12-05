using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// トースター専用のギミックパネル（エピソード8）。
/// ラジオのギミックパネルと同じく、暗い背景とメインパネルをポヨンと表示し、×ボタンで閉じる。
/// ギミックの中身は今後このクラスに追加していく。
/// </summary>
public class ToasterGimmickUI : MonoBehaviour
{
    [System.Serializable]
    public class Dial
    {
        [Tooltip("クリックを受けるボタン")]
        public Button button;

        [Tooltip("回す画像（空ならボタン自身を回す）")]
        public RectTransform rotateTarget;

        [Tooltip("正解の段数（最初の向きが 0。45 度ずつなら 0〜7）")]
        public int correctStep;

        // 計算用：これまでに回した角度と、何段目か
        [System.NonSerialized] public float currentAngle;
        [System.NonSerialized] public float displayAngle;
        [System.NonSerialized] public float baseAngle;
        [System.NonSerialized] public int step;
        [System.NonSerialized] public Tween tween;
    }

    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 画面全体オーバーレイ")]
    [SerializeField] private CanvasGroup overlayCanvasGroup;
    [SerializeField] private float overlayAlpha = 0.99f;

    [Header("■ メインパネル（トースターギミック枠）")]
    [SerializeField] private Transform mainPanelTransform;
    [SerializeField] private Button mainCloseButton;

    [Header("■ モーダル表示演出")]
    [SerializeField] private float popupDuration = 0.25f;
    [SerializeField] private float hideDuration = 0.15f;

    [Header("■ ダイヤル")]
    [Tooltip("クリックで回すダイヤル")]
    [SerializeField] private Dial[] dials;

    [Tooltip("1 回クリックで回す角度（右回り）")]
    [SerializeField] private float dialStepAngle = 45f;

    [Tooltip("1 回分回るのにかける時間（秒）")]
    [SerializeField] private float dialRotateDuration = 0.15f;

    [Header("■ スイッチ（レバー）")]
    [Tooltip("クリックを受けるスイッチのボタン")]
    [SerializeField] private Button switchButton;

    [Tooltip("上下に動かす画像（空ならボタン自身を動かす）")]
    [SerializeField] private RectTransform switchTarget;

    [Tooltip("上の位置（Y）")]
    [SerializeField] private float switchUpY = 85f;

    [Tooltip("下の位置（Y）")]
    [SerializeField] private float switchDownY = -95f;

    [Tooltip("下がるのにかける時間（秒）")]
    [SerializeField] private float switchDownDuration = 0.15f;

    [Tooltip("不正解のとき、下で待つ時間（秒）")]
    [SerializeField] private float switchWaitDuration = 0.3f;

    [Tooltip("不正解のとき、上に戻るのにかける時間（秒）")]
    [SerializeField] private float switchUpDuration = 0.3f;

    [Header("■ パネル内のメッセージ")]
    [Tooltip("メッセージウィンドウのルート（最初は非表示にしておく）")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    [Header("■ 正解したとき（ダイヤルが全部正解の段数で、スイッチを下げたとき）")]
    [Tooltip("パネル内に出すメッセージ（空なら出さない）。画面のどこかをクリックすると消える")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "トースターをセットした";

    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnSolved;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnSolved;

    [Tooltip("そのほかに呼ぶ処理")]
    [SerializeField] private UnityEngine.Events.UnityEvent onSolved = new UnityEngine.Events.UnityEvent();

    [Tooltip("正解した後にトースターをクリックしたときのメッセージ（パネルは開かない）")]
    [TextArea(2, 5)]
    [SerializeField] private string afterSolvedClickMessage = "トーストするものがない";

    [Header("■ 正解後にパネルを閉じたら、人形が飛び出す")]
    [Tooltip("パネルを閉じてから飛び出すまでの時間（秒）")]
    [SerializeField] private float launchDelay = 2f;

    [Tooltip("パネルを閉じてから、人形が着地して跳ね終わるまで表示して、画面のクリックを止める板（画面全体を覆う透明な Image。最初は非表示にしておく）")]
    [SerializeField] private GameObject launchInputBlocker;

    [Tooltip("飛び出すときに非表示にするオブジェクト（トースターの中の人形など）")]
    [SerializeField] private GameObject[] hideObjectsOnLaunch;

    [Tooltip("飛び出すときに表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnLaunch;

    [Tooltip("表示して飛ばすオブジェクト")]
    [SerializeField] private RectTransform launchObject;

    [Tooltip("飛んでいる間の親（指定すると、その親の最後の子に移して一番手前に出す。空なら親も表示順も変えない）")]
    [SerializeField] private RectTransform flightParent;

    [Tooltip("着地する位置（オブジェクトの中心。flightParent を指定したらその中の座標、空なら今の親の中の座標）")]
    [SerializeField] private Vector2 landingPosition = new Vector2(170f, -104.5f);

    [Tooltip("飛び上がる高さ（画面の外まで行く高さ）")]
    [SerializeField] private float launchJumpPower = 800f;

    [Tooltip("飛んでから着地するまでの時間（秒）")]
    [SerializeField] private float launchDuration = 1.2f;

    [Tooltip("着地後に跳ねる高さ（1 回目、2 回目…）")]
    [SerializeField] private float[] bounceHeights = { 80f, 30f };

    [Tooltip("1 回跳ねるのにかける時間（秒）")]
    [SerializeField] private float bounceDuration = 0.3f;

    [System.Serializable]
    public class NextRound
    {
        [Tooltip("このアイテムを選んでトースターをクリックすると、トースターをリセットしてパネルを開く")]
        public string requiredItemID;

        [Tooltip("トースターに入れたらアイテムを持ち物から消すか")]
        public bool consumeItem = true;

        [Tooltip("アイテムを入れたときに表示するオブジェクト（トースターに入ったパンなど）")]
        public GameObject[] showObjectsOnInsert;

        [Tooltip("この回で正解した（トースターをセットした）ときに非表示にするオブジェクト（1 回目の「正解したとき」の設定に加えて）")]
        public GameObject[] hideObjectsOnSolved;

        [Tooltip("この回で正解した（トースターをセットした）ときに表示するオブジェクト（1 回目の「正解したとき」の設定に加えて）")]
        public GameObject[] showObjectsOnSolved;

        [Tooltip("飛び出すときに非表示にするオブジェクト")]
        public GameObject[] hideObjectsOnLaunch;

        [Tooltip("飛び出すときに表示するオブジェクト")]
        public GameObject[] showObjectsOnLaunch;

        [Tooltip("表示して飛ばすオブジェクト")]
        public RectTransform launchObject;

        [Tooltip("着地する位置（オブジェクトの中心。今の親の中の座標）")]
        public Vector2 landingPosition;
    }

    [Header("■ 2 回目以降（別のアイテムを入れてもう一度）")]
    [Tooltip("1 回目（上の設定）のあと、順番に使う。ダイヤルの正解・タイミング・跳ね方は 1 回目と同じ")]
    [SerializeField] private NextRound[] nextRounds;

    private bool isSolved = false;
    private bool hasLaunched = false;

    // 今何回目か（0 = 1 回目。1 以上なら nextRounds[activeRound - 1] を使う）
    private int activeRound = 0;
    private bool isSwitchMoving = false;
    private Tween switchTween;
    private bool canCloseMessage = false;
    private bool isOpening = false;

    /// <summary>正解したか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        SetupDials();
        SetupSwitch();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (switchTween != null) switchTween.Kill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();

        if (dials == null) return;
        foreach (var dial in dials)
        {
            if (dial != null && dial.tween != null) dial.tween.Kill();
        }
    }

    // ================================================
    // ダイヤル
    // ================================================
    // ----
    // ダイヤルのボタンにクリック処理を登録し、最初の角度を覚える
    // ----
    private void SetupDials()
    {
        if (dials == null) return;

        foreach (var dial in dials)
        {
            if (dial == null || dial.button == null) continue;
            if (dial.rotateTarget == null) dial.rotateTarget = (RectTransform)dial.button.transform;

            dial.baseAngle = dial.rotateTarget.localEulerAngles.z;
            dial.currentAngle = 0f;
            dial.displayAngle = 0f;
            dial.step = 0;

            Dial target = dial;
            dial.button.onClick.AddListener(() => RotateDial(target));
        }
    }

    // ----
    // ダイヤルを右回りに 1 段回す
    // ----
    private void RotateDial(Dial dial)
    {
        // 正解した後は回さない
        if (isSolved) return;

        int stepsPerTurn = Mathf.Max(1, Mathf.RoundToInt(360f / dialStepAngle));
        dial.step = (dial.step + 1) % stepsPerTurn;

        // 連打されても角度がずれないよう、目標の角度を積み上げて、今の見た目の角度からそこへ回す
        float to = dial.currentAngle - dialStepAngle;
        dial.currentAngle = to;

        if (dial.tween != null) dial.tween.Kill();
        dial.tween = DOTween.To(() => dial.displayAngle, value =>
            {
                dial.displayAngle = value;
                dial.rotateTarget.localRotation = Quaternion.Euler(0f, 0f, dial.baseAngle + value);
            }, to, dialRotateDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true)
            .SetLink(dial.rotateTarget.gameObject);
    }

    // ----
    // 全部のダイヤルが正解の段数か
    // ----
    private bool AreDialsCorrect()
    {
        if (dials == null || dials.Length == 0) return false;

        foreach (var dial in dials)
        {
            if (dial == null || dial.button == null) continue;
            if (dial.step != dial.correctStep) return false;
        }
        return true;
    }

    // ================================================
    // スイッチ
    // ================================================
    // ----
    // スイッチのボタンにクリック処理を登録する
    // ----
    private void SetupSwitch()
    {
        if (switchButton == null) return;
        if (switchTarget == null) switchTarget = (RectTransform)switchButton.transform;

        switchButton.onClick.AddListener(OnClickSwitch);
    }

    // ----
    // スイッチを下げる。ダイヤルが正解なら下で止まって正解、不正解なら上に戻る
    // ----
    private void OnClickSwitch()
    {
        if (isSolved || isSwitchMoving || switchTarget == null) return;

        isSwitchMoving = true;
        if (switchTween != null) switchTween.Kill();

        switchTween = switchTarget.DOAnchorPosY(switchDownY, switchDownDuration)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(switchTarget.gameObject)
            .OnComplete(() =>
            {
                if (AreDialsCorrect())
                {
                    isSwitchMoving = false;
                    isSolved = true;
                    OnSolved();
                    return;
                }

                // 不正解：少し待ってから上に戻る
                switchTween = DOTween.Sequence()
                    .AppendInterval(switchWaitDuration)
                    .Append(switchTarget.DOAnchorPosY(switchUpY, switchUpDuration).SetEase(Ease.OutBack))
                    .SetUpdate(true)
                    .SetLink(switchTarget.gameObject)
                    .OnComplete(() => isSwitchMoving = false);
            });
    }

    // ----
    // 正解したときの処理
    // ----
    private void OnSolved()
    {
        SetActiveAll(hideObjectsOnSolved, false);
        SetActiveAll(showObjectsOnSolved, true);

        // 2 回目以降は、その回だけの非表示も行う
        NextRound round = GetNextRound();
        if (round != null)
        {
            SetActiveAll(round.hideObjectsOnSolved, false);
            SetActiveAll(round.showObjectsOnSolved, true);
        }

        onSolved.Invoke();

        ShowMessage(solvedMessage);
    }

    // ================================================
    // 人形が飛び出す
    // ================================================
    // ----
    // トースターの中の人形を消し、別の人形を画面の外まで飛ばして、着地点で跳ねさせる
    // ----
    private void Launch()
    {
        // 今の回の設定を使う（1 回目は上の設定、2 回目以降は nextRounds）
        NextRound round = GetNextRound();
        RectTransform target = GetLaunchObject();
        Vector2 landing = round != null ? round.landingPosition : landingPosition;

        SetActiveAll(round != null ? round.hideObjectsOnLaunch : hideObjectsOnLaunch, false);
        SetActiveAll(round != null ? round.showObjectsOnLaunch : showObjectsOnLaunch, true);

        if (target == null)
        {
            UnblockInput();
            return;
        }

        // ほかのオブジェクトより手前を飛ぶように、部屋の View の子にする（1 回目だけ。見た目の位置はそのまま）
        if (round == null && flightParent != null)
        {
            target.SetParent(flightParent, true);
            target.SetAsLastSibling();
        }

        target.gameObject.SetActive(true);
        target.DOKill();

        var sequence = DOTween.Sequence();
        sequence.Append(target.DOJumpAnchorPos(landing, launchJumpPower, 1, launchDuration).SetEase(Ease.Linear));
        if (bounceHeights != null)
        {
            foreach (var height in bounceHeights)
            {
                if (height <= 0f) continue;
                sequence.Append(target.DOJumpAnchorPos(landing, height, 1, bounceDuration).SetEase(Ease.Linear));
            }
        }
        // 着地して跳ね終わったら、クリックできるように戻す
        sequence.OnComplete(UnblockInput);
        sequence.OnKill(UnblockInput);
        sequence.SetLink(target.gameObject);
    }

    // ----
    // 今の回の設定（1 回目なら null）
    // ----
    private NextRound GetNextRound()
    {
        if (activeRound <= 0 || nextRounds == null || activeRound > nextRounds.Length) return null;
        return nextRounds[activeRound - 1];
    }

    // ----
    // 今の回に飛ばすオブジェクト
    // ----
    private RectTransform GetLaunchObject()
    {
        NextRound round = GetNextRound();
        return round != null ? round.launchObject : launchObject;
    }

    // ----
    // 次の回のために、ダイヤル・スイッチ・正解の状態を最初に戻す
    // ----
    private void ResetForNextRound()
    {
        isSolved = false;
        hasLaunched = false;
        isSwitchMoving = false;

        if (dials != null)
        {
            foreach (var dial in dials)
            {
                if (dial == null || dial.rotateTarget == null) continue;
                if (dial.tween != null) dial.tween.Kill();
                dial.step = 0;
                dial.currentAngle = 0f;
                dial.displayAngle = 0f;
                dial.rotateTarget.localRotation = Quaternion.Euler(0f, 0f, dial.baseAngle);
            }
        }

        if (switchTarget != null)
        {
            if (switchTween != null) switchTween.Kill();
            switchTarget.anchoredPosition = new Vector2(switchTarget.anchoredPosition.x, switchUpY);
        }

        HideMessageImmediate();
    }

    // ----
    // クリックを止める板を消す
    // ----
    private void UnblockInput()
    {
        if (launchInputBlocker != null) launchInputBlocker.SetActive(false);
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

    // ----
    // メッセージをポヨンと拡大表示
    // ----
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

    // ----
    // メッセージを縮小して消す
    // ----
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

    // ----
    // メッセージを即時非表示
    // ----
    private void HideMessageImmediate()
    {
        canCloseMessage = false;
        if (messageWindowObject == null) return;

        messageWindowObject.transform.DOKill();
        messageWindowObject.transform.localScale = Vector3.one;
        messageWindowObject.SetActive(false);
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;

        foreach (var obj in objects)
        {
            if (obj != null) obj.SetActive(active);
        }
    }

    /// <summary>
    /// ダイヤルが何段目か（0 = 最初の向き。45 度ずつなら 0〜7）
    /// </summary>
    public int GetDialStep(int index)
    {
        if (dials == null || index < 0 || index >= dials.Length || dials[index] == null) return 0;
        return dials[index].step;
    }

    // ================================================
    // 表示・非表示
    // ================================================
    /// <summary>
    /// トースターをクリックしたとき：正解前はパネルを開き、正解後はメッセージだけを出す
    /// </summary>
    public void OnClickToaster()
    {
        if (isSolved)
        {
            // 飛び出した後に、次の回のアイテムを選んでいれば、トースターに入れてもう一度
            if (hasLaunched && TryInsertNextItem()) return;

            if (!string.IsNullOrEmpty(afterSolvedClickMessage) && MessageUI.Instance != null)
            {
                MessageUI.Instance.ShowMessage(afterSolvedClickMessage);
            }
            return;
        }

        OpenPanel();
    }

    // ----
    // 次の回のアイテムを選んでいたら、入れてトースターをリセットし、パネルを開く
    // ----
    private bool TryInsertNextItem()
    {
        if (nextRounds == null || activeRound >= nextRounds.Length || InventoryManager.Instance == null) return false;

        NextRound next = nextRounds[activeRound];
        Item selected = InventoryManager.Instance.SelectedItem;
        if (next == null || selected == null || selected.id != next.requiredItemID) return false;

        if (next.consumeItem) InventoryManager.Instance.RemoveSelectedItem();
        SetActiveAll(next.showObjectsOnInsert, true);

        activeRound++;
        ResetForNextRound();
        OpenPanel();
        return true;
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
        // 正解した後に閉じたら、少し待って人形（2 回目以降はその回のもの）を飛び出させる
        RectTransform currentLaunchObject = GetLaunchObject();
        if (isSolved && !hasLaunched && currentLaunchObject != null)
        {
            hasLaunched = true;

            // 飛び出すまでの間は、画面のクリックを止める
            if (launchInputBlocker != null) launchInputBlocker.SetActive(true);

            DOVirtual.DelayedCall(launchDelay, Launch)
                .SetLink(currentLaunchObject.gameObject);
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
}
