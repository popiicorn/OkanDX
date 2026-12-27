using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

/// <summary>
/// お椀をドラッグして、左・中・右のエリアに決まった数ずつ並べるギミック。
/// 離したエリアの、空いている一番若い番号の場所に置かれる。
/// エリアの外や、いっぱいのエリアで離すと元の場所に戻る。
/// 正解の数になるとお椀が動かせなくなり、扉がスライドして開く。
/// お椀の親オブジェクトに付ける（位置はすべて、このオブジェクトの中での位置）。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class OwanArrangeGimmick : MonoBehaviour
{
    /// <summary>
    /// お椀を置くエリア
    /// </summary>
    [System.Serializable]
    public class OwanArea
    {
        [Tooltip("エリアの名前（見分ける用）")]
        public string areaName;

        [Tooltip("エリアの左端の X")]
        public float minX;

        [Tooltip("エリアの右端の X")]
        public float maxX;

        [Tooltip("お椀を置く場所。上から順番に埋まる（この数だけ置ける）")]
        public Vector2[] slotPositions;

        [Tooltip("正解の数")]
        public int answerCount;
    }

    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ お椀")]
    [Tooltip("動かすお椀。はじめは、シーンで置いてある場所に一番近い置き場所に入る")]
    [SerializeField] private OwanDragItem[] owans;

    [Header("■ エリア（左から順に）")]
    [SerializeField] private OwanArea[] areas;

    [Tooltip("置いたことになる高さの下端（お椀の中心の Y）")]
    [SerializeField] private float dropMinY = -20f;

    [Tooltip("置いたことになる高さの上端（お椀の中心の Y）")]
    [SerializeField] private float dropMaxY = 190f;

    [Tooltip("置く場所・元の場所へ動く時間（秒）")]
    [SerializeField] private float moveDuration = 0.2f;

    [Header("■ クリックしたときのボヨン")]
    [Tooltip("拡縮の大きさ（0.12 なら 88%～112%）")]
    [SerializeField] private float bounceStrength = 0.12f;

    [Tooltip("拡縮にかかる時間（秒）")]
    [SerializeField] private float bounceDuration = 0.35f;

    [Header("■ 正解したとき")]
    [Tooltip("スライドして開く扉")]
    [SerializeField] private RectTransform door;

    [Tooltip("開いたときの扉の X")]
    [SerializeField] private float doorOpenX = 141f;

    [Tooltip("正解してから扉が動き出すまでの時間（秒）")]
    [SerializeField] private float doorDelay = 0.3f;

    [Tooltip("扉が開くのにかかる時間（秒）")]
    [SerializeField] private float doorDuration = 0.6f;

    // ================================================
    // 内部状態
    // ================================================
    private RectTransform rectTransform;

    // どのお椀がどこにあるか（[エリア][場所の番号]。空いていれば null）
    private OwanDragItem[][] placed;

    private OwanDragItem draggingOwan;
    private Vector2 grabOffset;
    private bool isSolved;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();

        placed = new OwanDragItem[areas.Length][];
        for (int i = 0; i < areas.Length; i++)
        {
            placed[i] = new OwanDragItem[areas[i].slotPositions.Length];
        }

        foreach (OwanDragItem owan in owans)
        {
            if (owan == null) continue;

            owan.Setup(this);
            PlaceAtNearestSlot(owan);
        }

        SortByDepth();
    }

    private void OnDisable()
    {
        // ドラッグ中に画面が切り替わったら、元の場所に戻しておく
        if (draggingOwan != null)
        {
            OwanDragItem owan = draggingOwan;
            draggingOwan = null;

            if (TryFindSlot(owan, out int area, out int slot))
            {
                SetPosition(owan, areas[area].slotPositions[slot]);
            }
        }
    }

    // ================================================
    // ドラッグ処理（OwanDragItem から呼ばれる）
    // ================================================
    /// <summary>
    /// お椀を押したとき：ボヨンと拡縮させる（正解したあとは反応しない）
    /// </summary>
    public void OnPressOwan(OwanDragItem owan)
    {
        if (isSolved) return;

        owan.PlayBounce(bounceStrength, bounceDuration);
    }

    /// <summary>
    /// お椀のドラッグを始める
    /// </summary>
    public void OnBeginDragOwan(OwanDragItem owan, PointerEventData eventData)
    {
        if (isSolved || draggingOwan != null) return;
        if (!TryGetLocalPoint(eventData, out Vector2 localPoint)) return;

        owan.transform.DOKill();
        draggingOwan = owan;
        grabOffset = (Vector2)owan.transform.localPosition - localPoint;

        // 動かしている間は一番手前に出す
        owan.transform.SetAsLastSibling();
    }

    /// <summary>
    /// お椀をマウスに合わせて動かす
    /// </summary>
    public void OnDragOwan(OwanDragItem owan, PointerEventData eventData)
    {
        if (draggingOwan != owan) return;
        if (!TryGetLocalPoint(eventData, out Vector2 localPoint)) return;

        SetPosition(owan, localPoint + grabOffset);
    }

    /// <summary>
    /// お椀を離す：エリアに置けるなら置き、置けないなら元の場所に戻す
    /// </summary>
    public void OnEndDragOwan(OwanDragItem owan)
    {
        if (draggingOwan != owan) return;
        draggingOwan = null;

        if (!TryFindSlot(owan, out int area, out int slot)) return;

        // 持ち上げたお椀の場所も「空き」として数える（同じエリアに置き直せるように）
        placed[area][slot] = null;

        int dropArea = FindArea(owan.transform.localPosition);
        int emptySlot = dropArea >= 0 ? FindEmptySlot(dropArea) : -1;
        if (emptySlot >= 0)
        {
            area = dropArea;
            slot = emptySlot;
        }

        placed[area][slot] = owan;

        // 最後の 1 個を離した瞬間に、もう動かせなくする
        isSolved = IsCorrect();
        bool openDoor = isSolved;

        owan.transform.DOLocalMove(ToLocalPosition(owan, areas[area].slotPositions[slot]), moveDuration)
            .SetEase(Ease.OutQuad)
            .SetLink(owan.gameObject)
            .OnComplete(SortByDepth);

        if (openDoor) OpenDoor();
    }

    // ================================================
    // 正解
    // ================================================
    private bool IsCorrect()
    {
        for (int i = 0; i < areas.Length; i++)
        {
            int count = 0;
            foreach (OwanDragItem owan in placed[i])
            {
                if (owan != null) count++;
            }

            if (count != areas[i].answerCount) return false;
        }

        return true;
    }

    private void OpenDoor()
    {
        if (door == null) return;

        door.DOAnchorPosX(doorOpenX, doorDuration)
            .SetDelay(moveDuration + doorDelay)
            .SetEase(Ease.InOutQuad)
            .SetLink(door.gameObject);
    }

    // ================================================
    // 置き場所
    // ================================================
    // ----
    // 一番近い空き場所に入れる（はじめの配置用）
    // ----
    private void PlaceAtNearestSlot(OwanDragItem owan)
    {
        Vector2 position = owan.transform.localPosition;
        int bestArea = -1;
        int bestSlot = -1;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < areas.Length; i++)
        {
            for (int j = 0; j < placed[i].Length; j++)
            {
                if (placed[i][j] != null) continue;

                float distance = (areas[i].slotPositions[j] - position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestArea = i;
                    bestSlot = j;
                }
            }
        }

        if (bestArea < 0)
        {
            Debug.LogWarning($"[OwanArrangeGimmick] {owan.name} を置く場所がありません");
            return;
        }

        placed[bestArea][bestSlot] = owan;
        SetPosition(owan, areas[bestArea].slotPositions[bestSlot]);
    }

    private bool TryFindSlot(OwanDragItem owan, out int area, out int slot)
    {
        for (area = 0; area < placed.Length; area++)
        {
            slot = System.Array.IndexOf(placed[area], owan);
            if (slot >= 0) return true;
        }

        area = -1;
        slot = -1;
        return false;
    }

    private int FindArea(Vector2 position)
    {
        if (position.y < dropMinY || position.y > dropMaxY) return -1;

        for (int i = 0; i < areas.Length; i++)
        {
            if (position.x >= areas[i].minX && position.x < areas[i].maxX) return i;
        }

        return -1;
    }

    private int FindEmptySlot(int area)
    {
        for (int i = 0; i < placed[area].Length; i++)
        {
            if (placed[area][i] == null) return i;
        }

        return -1;
    }

    // ----
    // 手前（下）にあるお椀ほど前に表示する
    // ----
    private void SortByDepth()
    {
        List<KeyValuePair<float, Transform>> order = new List<KeyValuePair<float, Transform>>();
        for (int i = 0; i < placed.Length; i++)
        {
            for (int j = 0; j < placed[i].Length; j++)
            {
                if (placed[i][j] == null) continue;
                order.Add(new KeyValuePair<float, Transform>(areas[i].slotPositions[j].y, placed[i][j].transform));
            }
        }

        order.Sort((a, b) => b.Key.CompareTo(a.Key));
        foreach (KeyValuePair<float, Transform> pair in order)
        {
            pair.Value.SetAsLastSibling();
        }

        // 別のお椀を動かしている途中なら、それは一番手前のままにする
        if (draggingOwan != null) draggingOwan.transform.SetAsLastSibling();
    }

    // ================================================
    // 位置の計算
    // ================================================
    private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 localPoint)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform, eventData.position, eventData.pressEventCamera, out localPoint);
    }

    private static Vector3 ToLocalPosition(OwanDragItem owan, Vector2 position)
    {
        return new Vector3(position.x, position.y, owan.transform.localPosition.z);
    }

    private static void SetPosition(OwanDragItem owan, Vector2 position)
    {
        owan.transform.localPosition = ToLocalPosition(owan, position);
    }
}
