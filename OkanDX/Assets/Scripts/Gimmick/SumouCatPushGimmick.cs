using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 決めたアイテム（力士になったネコ）を選んで石をクリックすると、ネコが現れて樽に張り手をするギミック。
/// 2 枚の絵を交互に切り替え、最初はゆっくり、だんだん速く連打する。石は 1 発ごとに左へずれて、最後に樽から落ちる（落ちたあとはクリックに反応しない）。
/// 石（ClickableObject と同じオブジェクト）に付ける。アイテムを選んでいないときは ClickableObject の通常の処理になる。
/// </summary>
[RequireComponent(typeof(ClickableObject))]
public class SumouCatPushGimmick : MonoBehaviour, IClickInterceptor
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 使うアイテム")]
    [SerializeField] private string itemID = "Item_0907";

    [Tooltip("ON にすると、使ったアイテムを持ち物から消す")]
    [SerializeField] private bool consumeItem = true;

    [Header("■ ネコ")]
    [Tooltip("張り手をするネコの親オブジェクト")]
    [SerializeField] private GameObject pushCat;

    [Tooltip("張り手の絵 1")]
    [SerializeField] private GameObject pushFrame1;

    [Tooltip("張り手の絵 2")]
    [SerializeField] private GameObject pushFrame2;

    [Tooltip("終わったあとに表示する疲れたネコ")]
    [SerializeField] private GameObject tiredCat;

    [Header("■ 張り手のリズム")]
    [Tooltip("ネコが現れてから最初の張り手までの時間（秒）")]
    [SerializeField] private float startDelay = 0.5f;

    [Tooltip("ゆっくり打つ回数（ドンドンドンドン）")]
    [SerializeField] private int slowCount = 4;

    [Tooltip("ゆっくり打つときの間隔（秒）")]
    [SerializeField] private float slowInterval = 0.35f;

    [Tooltip("連打の回数（ドドドドド！）")]
    [SerializeField] private int fastCount = 18;

    [Tooltip("連打の間隔（秒）")]
    [SerializeField] private float fastInterval = 0.07f;

    [Tooltip("連打の最初の何発で、ゆっくりから最高速まで上げるか")]
    [SerializeField] private int accelerateCount = 4;

    [Header("■ 樽の揺れ")]
    [SerializeField] private RectTransform barrel;

    [Tooltip("1 発ごとに樽が左へ動く幅（すぐ元に戻る）")]
    [SerializeField] private float barrelPushX = 6f;

    [Header("■ 石の動き（石の親オブジェクトの中での位置。石を別の親に移したら直すこと）")]
    [Tooltip("張り手が終わったときの石の X（樽のふち）")]
    [SerializeField] private float stoneEdgeX = -110f;

    [Tooltip("1 発ごとに石が左右に傾く角度")]
    [SerializeField] private float stoneTiltAngle = 3f;

    [Tooltip("落ちる直前に左へ傾く角度")]
    [SerializeField] private float stoneTipAngle = 35f;

    [Tooltip("落ちる直前に傾く時間（秒）")]
    [SerializeField] private float stoneTipDuration = 0.25f;

    [Tooltip("石が落ちる場所")]
    [SerializeField] private Vector2 stoneLandPosition = new Vector2(-290f, -112f);

    [Tooltip("落ちたあとの石の角度")]
    [SerializeField] private float stoneLandAngle = 0f;

    [Tooltip("落ちる時間（秒）")]
    [SerializeField] private float stoneFallDuration = 0.4f;

    [Tooltip("落ちたあとに弾む高さ")]
    [SerializeField] private float stoneBounceHeight = 18f;

    [Header("■ 終わったら")]
    [Tooltip("石が落ちてから疲れたネコに替わるまでの時間（秒）")]
    [SerializeField] private float tiredDelay = 0.5f;

    [Tooltip("石が落ちたら開けられるようにするもの（樽のフタ）")]
    [SerializeField] private ClickToggleObjects[] unblockOnComplete;

    [Tooltip("動いている間だけ表示して、画面のクリックを止める透明な板（最初は非表示にしておく）")]
    [SerializeField] private GameObject inputBlocker;

    private RectTransform stone;
    private ShakeTargetOnEnable clickShake;
    private bool isPlaying = false;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        stone = (RectTransform)transform;
        clickShake = GetComponent<ShakeTargetOnEnable>();
    }

    // ================================================
    // クリック処理（ClickableObject から呼ばれる）
    // ================================================
    /// <summary>
    /// 決めたアイテムを選んでいれば、張り手を始める
    /// </summary>
    public bool TryInterceptClick()
    {
        if (isPlaying) return true;
        if (InventoryManager.Instance == null) return false;

        Item selected = InventoryManager.Instance.SelectedItem;
        if (selected == null || selected.id != itemID) return false;

        if (consumeItem) InventoryManager.Instance.RemoveItemByID(itemID);
        if (MessageUI.Instance != null) MessageUI.Instance.HideImmediate();

        Play();
        return true;
    }

    // ================================================
    // 張り手 → 石が落ちる → 疲れたネコ
    // ================================================
    private void Play()
    {
        isPlaying = true;

        // クリックで揺れる演出と重ならないように止めておく
        if (clickShake != null) clickShake.enabled = false;
        if (inputBlocker != null) inputBlocker.SetActive(true);

        ShowFrame(true);
        if (pushCat != null) pushCat.SetActive(true);

        Vector2 stoneStart = stone.anchoredPosition;
        Vector2 barrelStart = barrel != null ? barrel.anchoredPosition : Vector2.zero;
        int total = Mathf.Max(1, slowCount + fastCount);

        var sequence = DOTween.Sequence();
        float time = startDelay;

        // ---- 張り手 ----
        for (int i = 0; i < total; i++)
        {
            float interval = GetInterval(i);
            float moveTime = Mathf.Min(interval, 0.15f);
            bool useFrame1 = i % 2 == 1;
            float stoneX = Mathf.Lerp(stoneStart.x, stoneEdgeX, (i + 1f) / total);
            float tilt = (i % 2 == 0) ? stoneTiltAngle : -stoneTiltAngle;

            sequence.InsertCallback(time, () => ShowFrame(useFrame1));
            sequence.Insert(time, stone.DOAnchorPosX(stoneX, moveTime).SetEase(Ease.OutQuad));
            sequence.Insert(time, stone.DOLocalRotate(new Vector3(0f, 0f, tilt), moveTime).SetEase(Ease.OutQuad));

            if (barrel != null)
            {
                sequence.Insert(time, barrel.DOAnchorPosX(barrelStart.x - barrelPushX, moveTime * 0.4f).SetEase(Ease.OutQuad));
                sequence.Insert(time + moveTime * 0.4f, barrel.DOAnchorPosX(barrelStart.x, moveTime * 0.6f).SetEase(Ease.InOutQuad));
            }

            time += interval;
        }

        // ---- ふちで傾いて、左下へ落ちる ----
        sequence.Insert(time, stone.DOLocalRotate(new Vector3(0f, 0f, stoneTipAngle), stoneTipDuration).SetEase(Ease.InQuad));
        time += stoneTipDuration;

        sequence.Insert(time, stone.DOAnchorPosX(stoneLandPosition.x, stoneFallDuration).SetEase(Ease.Linear));
        sequence.Insert(time, stone.DOAnchorPosY(stoneLandPosition.y, stoneFallDuration).SetEase(Ease.InQuad));
        sequence.Insert(time, stone.DOLocalRotate(new Vector3(0f, 0f, stoneLandAngle), stoneFallDuration).SetEase(Ease.InQuad));
        time += stoneFallDuration;

        // ---- 少し弾んで止まる ----
        sequence.Insert(time, stone.DOAnchorPosY(stoneLandPosition.y + stoneBounceHeight, 0.1f).SetEase(Ease.OutQuad));
        sequence.Insert(time + 0.1f, stone.DOAnchorPosY(stoneLandPosition.y, 0.1f).SetEase(Ease.InQuad));

        sequence.AppendInterval(tiredDelay);
        sequence.SetLink(gameObject).OnComplete(Complete);
    }

    // ----
    // i 発目を打ってから次までの間隔（ゆっくり → だんだん速く → 連打）
    // ----
    private float GetInterval(int index)
    {
        if (index < slowCount) return slowInterval;

        float rate = Mathf.Clamp01((index - slowCount + 1f) / Mathf.Max(1, accelerateCount));
        return Mathf.Lerp(slowInterval, fastInterval, rate);
    }

    private void ShowFrame(bool showFrame1)
    {
        if (pushFrame1 != null) pushFrame1.SetActive(showFrame1);
        if (pushFrame2 != null) pushFrame2.SetActive(!showFrame1);
    }

    private void Complete()
    {
        isPlaying = false;

        if (pushCat != null) pushCat.SetActive(false);
        if (tiredCat != null) tiredCat.SetActive(true);

        if (unblockOnComplete != null)
        {
            foreach (var toggle in unblockOnComplete)
            {
                if (toggle != null) toggle.Unblock();
            }
        }

        // 落ちた石はもうクリックに反応させない
        Graphic stoneGraphic = GetComponent<Graphic>();
        if (stoneGraphic != null) stoneGraphic.raycastTarget = false;

        if (inputBlocker != null) inputBlocker.SetActive(false);
    }
}
