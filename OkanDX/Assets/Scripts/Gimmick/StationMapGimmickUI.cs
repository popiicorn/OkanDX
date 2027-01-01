using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// 路線図のギミックパネル（エピソード10）。
/// 部屋の路線図（Obj_Map）をクリックするとパネルが開き、動物のマークを 2 つクリックして入れ替える。
/// シーンに置いたマークの位置が正解で、ゲーム開始時にバラバラに並べ替える。並びはパネルを閉じても残る。
/// 正解すると動かせなくなり、パネルを閉じたときにネコが落ちてきて跳ねる。
/// </summary>
public class StationMapGimmickUI : MonoBehaviour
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

    [Header("■ 動物のマーク")]
    [Tooltip("入れ替えるマーク。シーンに置いた位置がそのまま正解の位置になる")]
    [SerializeField] private RectTransform[] marks;

    [Tooltip("選んだときの大きさ（1 = 元の大きさ）")]
    [SerializeField] private float selectedScale = 1.2f;

    [Tooltip("選んでいる間、左右に揺れる角度（0 なら揺れない）")]
    [SerializeField] private float selectedSwingAngle = 5f;

    [Tooltip("入れ替えにかける時間（秒）")]
    [SerializeField] private float swapDuration = 0.25f;

    [Header("■ 正解したとき")]
    [Tooltip("正解したときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string solvedMessage = "発車オーライ！";

    [Tooltip("正解したときに非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnSolved;

    [Header("■ 正解してパネルを閉じたとき（ネコが落ちる）")]
    [Tooltip("表示して落とすオブジェクト（シーンに置いた位置に着地する）")]
    [SerializeField] private RectTransform dropObject;

    [Tooltip("落ち始める高さ（Inspector の Pos Y）")]
    [SerializeField] private float dropStartY = 111f;

    [Tooltip("落ちるのにかける時間（秒）")]
    [SerializeField] private float dropDuration = 0.45f;

    [Tooltip("着地したあとに跳ねる高さ（上から順に跳ねる）")]
    [SerializeField] private float[] bounceHeights = { 70f, 25f };

    [Tooltip("最初に跳ねるのにかける時間（秒）。2 回目からは高さに合わせて短くなる")]
    [SerializeField] private float bounceDuration = 0.4f;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    // 場所ごとの正解の位置（marks の登録順）と、今その場所にあるマークの番号
    private Vector2[] slotPositions;
    private int[] slotMarks;

    private int selectedMark = NO_SELECTION;
    private bool isSwapping = false;
    private bool isOpening = false;
    private bool canCloseMessage = false;
    private bool isSolved = false;
    private bool hasDropped = false;

    private const int NO_SELECTION = -1;

    /// <summary>正解したか</summary>
    public bool IsSolved => isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        SetupMarks();
        Shuffle();

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (marks != null)
        {
            foreach (RectTransform mark in marks)
            {
                if (mark != null) mark.DOKill();
            }
        }
    }

    // ----
    // シーンに置いた位置を正解として覚えて、クリックを受け取れるようにする
    // ----
    private void SetupMarks()
    {
        slotPositions = new Vector2[marks.Length];
        slotMarks = new int[marks.Length];

        for (int i = 0; i < marks.Length; i++)
        {
            slotMarks[i] = i;
            if (marks[i] == null)
            {
                Debug.LogWarning($"[StationMapGimmickUI] {i + 1} 番目のマークが空です");
                continue;
            }

            slotPositions[i] = marks[i].anchoredPosition;

            EventTrigger trigger = marks[i].GetComponent<EventTrigger>();
            if (trigger == null) trigger = marks[i].gameObject.AddComponent<EventTrigger>();

            int index = i;
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => OnClickMark(index));
            trigger.triggers.Add(entry);
        }
    }

    // ----
    // バラバラに並べ替える（どのマークも正解の場所には置かない）
    // ----
    private void Shuffle()
    {
        // サットロのアルゴリズム：必ず全部のマークが元と違う場所になる
        for (int i = slotMarks.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i);
            (slotMarks[i], slotMarks[j]) = (slotMarks[j], slotMarks[i]);
        }

        for (int i = 0; i < slotMarks.Length; i++)
        {
            RectTransform mark = marks[slotMarks[i]];
            if (mark != null) mark.anchoredPosition = slotPositions[i];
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
    // マークの入れ替え
    // ================================================
    // ----
    // マークをクリック：1 つ目は選択、2 つ目で入れ替える。同じマークなら選択をやめる
    // ----
    private void OnClickMark(int index)
    {
        if (isSolved || isSwapping) return;
        if (messageWindowObject != null && messageWindowObject.activeSelf) return;

        if (selectedMark == NO_SELECTION)
        {
            selectedMark = index;
            PlaySelected(marks[index]);
            return;
        }

        int first = selectedMark;
        selectedMark = NO_SELECTION;

        if (first == index)
        {
            ResetMarkLook(marks[index], true);
            return;
        }

        Swap(first, index);
    }

    private void Swap(int markA, int markB)
    {
        int slotA = System.Array.IndexOf(slotMarks, markA);
        int slotB = System.Array.IndexOf(slotMarks, markB);
        slotMarks[slotA] = markB;
        slotMarks[slotB] = markA;

        isSwapping = true;
        ResetMarkLook(marks[markA], true);
        marks[markB].SetAsLastSibling();
        marks[markA].SetAsLastSibling();

        DOTween.Sequence()
            .Join(marks[markA].DOAnchorPos(slotPositions[slotB], swapDuration).SetEase(Ease.OutQuad))
            .Join(marks[markB].DOAnchorPos(slotPositions[slotA], swapDuration).SetEase(Ease.OutQuad))
            .SetUpdate(true)
            .SetLink(gameObject)
            .OnComplete(() =>
            {
                isSwapping = false;
                CheckSolved();
            });
    }

    // ----
    // 選んだマークを大きくして、ゆらゆら揺らす
    // ----
    private void PlaySelected(RectTransform mark)
    {
        mark.SetAsLastSibling();
        mark.DOKill();
        mark.DOScale(selectedScale, 0.1f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(mark.gameObject);

        if (selectedSwingAngle <= 0f) return;
        mark.localRotation = Quaternion.Euler(0f, 0f, -selectedSwingAngle);
        mark.DOLocalRotate(new Vector3(0f, 0f, selectedSwingAngle), 0.3f)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true)
            .SetLink(mark.gameObject);
    }

    // ----
    // 選んでいないときの大きさと角度に戻す
    // ----
    private static void ResetMarkLook(RectTransform mark, bool animate)
    {
        mark.DOKill();
        mark.localRotation = Quaternion.identity;
        if (animate) mark.DOScale(1f, 0.1f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(mark.gameObject);
        else mark.localScale = Vector3.one;
    }

    // ----
    // 全部のマークが正解の場所にあれば正解
    // ----
    private void CheckSolved()
    {
        if (isSolved || slotMarks.Length == 0) return;

        for (int i = 0; i < slotMarks.Length; i++)
        {
            if (slotMarks[i] != i) return;
        }

        isSolved = true;

        // 正解したあとは動かせない
        foreach (RectTransform mark in marks)
        {
            Graphic graphic = mark != null ? mark.GetComponent<Graphic>() : null;
            if (graphic != null) graphic.raycastTarget = false;
        }

        if (hideObjectsOnSolved != null)
        {
            foreach (GameObject obj in hideObjectsOnSolved)
            {
                if (obj != null) obj.SetActive(false);
            }
        }

        ShowMessage(solvedMessage);
    }

    // ================================================
    // ネコを落とす
    // ================================================
    // ----
    // 路線図の下に出して、シーンに置いた位置まで落とし、その場で跳ねさせる
    // ----
    private void Drop()
    {
        hasDropped = true;
        if (dropObject == null) return;

        dropObject.DOKill();
        Vector2 landing = dropObject.anchoredPosition;
        dropObject.anchoredPosition = new Vector2(landing.x, dropStartY);
        dropObject.gameObject.SetActive(true);

        Sequence seq = DOTween.Sequence()
            .AppendInterval(hideDuration)
            .Append(dropObject.DOAnchorPosY(landing.y, dropDuration).SetEase(Ease.InQuad));

        if (bounceHeights != null && bounceHeights.Length > 0 && bounceHeights[0] > 0f)
        {
            foreach (float height in bounceHeights)
            {
                if (height <= 0f) continue;

                // 低く跳ねるときほど短い時間にする
                float half = bounceDuration * Mathf.Sqrt(height / bounceHeights[0]) * 0.5f;
                seq.Append(dropObject.DOAnchorPosY(landing.y + height, half).SetEase(Ease.OutQuad));
                seq.Append(dropObject.DOAnchorPosY(landing.y, half).SetEase(Ease.InQuad));
            }
        }

        seq.SetLink(dropObject.gameObject);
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
        // 入れ替えの途中は、終わるまで閉じない
        if (isSwapping) return;

        // 正解した後に初めて閉じたときは、ネコを落とす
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
    /// 即時非表示（選んでいたマークは選択をやめる。並びはそのまま残る）
    /// </summary>
    public void HideImmediate()
    {
        HideMessageImmediate();

        if (selectedMark != NO_SELECTION)
        {
            ResetMarkLook(marks[selectedMark], false);
            selectedMark = NO_SELECTION;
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
