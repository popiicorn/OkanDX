using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 左右にスライドして開くドア。
/// OpenDoor を呼ぶと（ClickEventInterceptor などのイベントに登録する）、左右の戸が動いて開き、
/// 開き切ったらゴールのボタンなどを表示する。
/// </summary>
public class SlideOpenDoor : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 左右の戸")]
    [Tooltip("左の戸")]
    [SerializeField] private RectTransform leftDoor;

    [Tooltip("左の戸が開いたときの X 座標（Inspector の Pos X）")]
    [SerializeField] private float leftOpenX = -243f;

    [Tooltip("右の戸")]
    [SerializeField] private RectTransform rightDoor;

    [Tooltip("右の戸が開いたときの X 座標（Inspector の Pos X）")]
    [SerializeField] private float rightOpenX = 247f;

    [Header("■ 開く動き")]
    [Tooltip("開き始めるまでの待ち時間（秒）")]
    [SerializeField] private float openDelay = 0.2f;

    [Tooltip("開くのにかける時間（秒）")]
    [SerializeField] private float openDuration = 0.8f;

    [Tooltip("動き方（InOutCubic: ゆっくり動き出して、ゆっくり止まる）")]
    [SerializeField] private Ease openEase = Ease.InOutCubic;

    [Header("■ 表示の切り替え")]
    [Tooltip("開き始めるときに非表示にするオブジェクト（貼り紙など）")]
    [SerializeField] private GameObject[] hideOnOpen;

    [Tooltip("開き切ったときに表示するオブジェクト（ゴールのボタンなど）")]
    [SerializeField] private GameObject[] showOnOpened;

    [Tooltip("開くときのメッセージ（空なら出さない）")]
    [TextArea(2, 5)]
    [SerializeField] private string openMessage = "あいたで";

    [Header("■ 開き切ったときの処理")]
    [Tooltip("開き切ったときに呼ぶ処理（電光掲示板の切り替えなど）")]
    [SerializeField] private UnityEvent onOpened;

    private bool isOpened = false;

    // ================================================
    // ドアを開ける
    // ================================================
    /// <summary>
    /// ドアを左右に開く（1 回だけ。2 回目以降は何もしない）
    /// </summary>
    public void OpenDoor()
    {
        if (isOpened) return;
        isOpened = true;

        // 開いたあとのドアは、クリックを受け取らないようにする
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
        }

        SetActiveAll(hideOnOpen, false);

        if (!string.IsNullOrEmpty(openMessage) && MessageUI.Instance != null)
        {
            MessageUI.Instance.ShowMessage(openMessage);
        }

        Sequence sequence = DOTween.Sequence().SetLink(gameObject);
        sequence.AppendInterval(openDelay);
        if (leftDoor != null) sequence.Insert(openDelay, leftDoor.DOAnchorPosX(leftOpenX, openDuration).SetEase(openEase));
        if (rightDoor != null) sequence.Insert(openDelay, rightDoor.DOAnchorPosX(rightOpenX, openDuration).SetEase(openEase));
        sequence.OnComplete(() =>
        {
            SetActiveAll(showOnOpened, true);
            if (onOpened != null) onOpened.Invoke();
        });
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;

        foreach (GameObject obj in objects)
        {
            if (obj != null) obj.SetActive(active);
        }
    }
}
