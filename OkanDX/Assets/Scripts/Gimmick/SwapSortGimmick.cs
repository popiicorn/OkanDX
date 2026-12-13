using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 並んだピース（紙など）を、2 枚クリックして入れ替えながら正しい並びにするギミック。
/// シーンに置いた並びが正解で、開始時に毎回ランダムに並べ替える。
/// 判定は「それぞれの場所に正しい文字のピースがあるか」なので、同じ文字のピースはどちらを置いても正解になる。
/// 正解したら入れ替えをロックし、オブジェクトの表示・非表示を切り替える。
/// </summary>
public class SwapSortGimmick : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ ピース（正解の並び順に登録）")]
    [Tooltip("並べ替えるピース。シーンに置いた位置がそのまま正解の位置になる")]
    [SerializeField] private List<SwapSortPiece> pieces = new List<SwapSortPiece>();

    [Header("■ 入れ替えの演出")]
    [Tooltip("入れ替えにかける時間（秒）")]
    [SerializeField] private float swapDuration = 0.25f;

    [SerializeField] private Ease swapEase = Ease.OutQuad;

    [Header("■ 正解したら")]
    [Tooltip("正解してから表示を切り替えるまでの時間（秒）")]
    [SerializeField] private float completeDelay = 0.5f;

    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideOnComplete;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showOnComplete;

    [Tooltip("正解したときのメッセージ（空ならメッセージなし）")]
    [TextArea(2, 5)]
    [SerializeField] private string completeMessage = "";

    // シャッフルし直す回数の上限（全部同じ文字のときに終わらなくならないように）
    private const int MAX_SHUFFLE_ATTEMPTS = 100;

    // 場所ごとの位置と正解の文字（pieces の登録順）
    private readonly List<Vector3> slotPositions = new List<Vector3>();
    private readonly List<string> correctLetters = new List<string>();

    // 今どの場所にどのピースがあるか
    private SwapSortPiece[] slotPieces;

    private SwapSortPiece selectedPiece;
    private bool isSwapping = false;
    private bool isCompleted = false;

    /// <summary>正解して入れ替えがロックされたか</summary>
    public bool IsCompleted => isCompleted;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        // シーンに置いた並びを正解として覚える
        slotPieces = new SwapSortPiece[pieces.Count];
        for (int i = 0; i < pieces.Count; i++)
        {
            SwapSortPiece piece = pieces[i];
            if (piece == null)
            {
                Debug.LogWarning($"[SwapSortGimmick] {i + 1} 番目のピースが空です");
                slotPositions.Add(Vector3.zero);
                correctLetters.Add(null);
                continue;
            }

            slotPositions.Add(piece.transform.localPosition);
            correctLetters.Add(piece.Letter);
            piece.Setup(this);
        }
    }

    private void Start()
    {
        Shuffle();
    }

    // ================================================
    // シャッフル
    // ================================================
    /// <summary>
    /// ピースをランダムに並べ替える。最初から正解の並びにはしない
    /// </summary>
    public void Shuffle()
    {
        List<SwapSortPiece> order = new List<SwapSortPiece>(pieces);

        for (int attempt = 0; attempt < MAX_SHUFFLE_ATTEMPTS; attempt++)
        {
            // フィッシャー–イェーツのシャッフル
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            for (int i = 0; i < order.Count; i++) slotPieces[i] = order[i];
            if (!IsSolved()) break;
        }

        for (int i = 0; i < slotPieces.Length; i++)
        {
            if (slotPieces[i] == null) continue;

            slotPieces[i].transform.DOKill();
            slotPieces[i].transform.localPosition = slotPositions[i];
        }
    }

    // ================================================
    // クリック処理（SwapSortPiece から呼ばれる）
    // ================================================
    /// <summary>
    /// ピースがクリックされたとき。1 枚目は選択、2 枚目で入れ替える。処理した場合は true を返す
    /// </summary>
    public bool OnPieceClicked(SwapSortPiece piece)
    {
        // 正解した後は ClickableObject の通常の処理（調べたときのメッセージなど）に任せる
        if (isCompleted) return false;

        // 入れ替え中のクリックは受け付けない（押した演出だけ）
        if (isSwapping) return true;

        if (selectedPiece == null)
        {
            selectedPiece = piece;
            piece.SetSelected(true);
            return true;
        }

        // 同じピースをもう一度押したら選択をやめる
        if (selectedPiece == piece)
        {
            piece.SetSelected(false);
            selectedPiece = null;
            return true;
        }

        SwapSortPiece first = selectedPiece;
        selectedPiece = null;
        first.SetSelected(false);
        Swap(first, piece);
        return true;
    }

    // ================================================
    // 入れ替え
    // ================================================
    private void Swap(SwapSortPiece a, SwapSortPiece b)
    {
        int slotA = System.Array.IndexOf(slotPieces, a);
        int slotB = System.Array.IndexOf(slotPieces, b);
        if (slotA < 0 || slotB < 0) return;

        slotPieces[slotA] = b;
        slotPieces[slotB] = a;

        isSwapping = true;

        // ClickableObject のクリック演出（ポヨン）がこの後に Tween を止めてしまうので、動かすのは次のフレームから
        DOVirtual.DelayedCall(0f, () =>
        {
            a.transform.DOKill();
            b.transform.DOKill();
            a.transform.localScale = Vector3.one;
            b.transform.localScale = Vector3.one;

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Join(a.transform.DOLocalMove(slotPositions[slotB], swapDuration).SetEase(swapEase));
            seq.Join(b.transform.DOLocalMove(slotPositions[slotA], swapDuration).SetEase(swapEase));
            seq.OnComplete(() =>
            {
                isSwapping = false;
                if (IsSolved()) Complete();
            });
        }).SetLink(gameObject);
    }

    // ----
    // 全部の場所に正しい文字のピースがあるか
    // ----
    private bool IsSolved()
    {
        for (int i = 0; i < slotPieces.Length; i++)
        {
            if (slotPieces[i] == null) continue;
            if (slotPieces[i].Letter != correctLetters[i]) return false;
        }
        return slotPieces.Length > 0;
    }

    // ================================================
    // 正解したとき
    // ================================================
    private void Complete()
    {
        if (isCompleted) return;
        isCompleted = true;

        if (!string.IsNullOrEmpty(completeMessage) && MessageUI.Instance != null)
        {
            MessageUI.Instance.ShowMessage(completeMessage);
        }

        DOVirtual.DelayedCall(completeDelay, () =>
        {
            SetActiveAll(hideOnComplete, false);
            SetActiveAll(showOnComplete, true);
        }).SetLink(gameObject);
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;

        foreach (var obj in objects)
        {
            if (obj != null) obj.SetActive(active);
        }
    }
}
