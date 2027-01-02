using UnityEngine;
using TMPro;
using DG.Tweening;

/// <summary>
/// 電光掲示板の文字。
/// 文字を右から左へ流して繰り返す。ShowFixedMessage を呼ぶと、流すのをやめて固定の文字を真ん中に出す。
/// 枠からはみ出した文字は、親に付けた RectMask2D で隠す。
/// </summary>
public class ScrollingBoardText : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 表示する場所")]
    [Tooltip("文字が見える範囲（RectMask2D を付けた枠）")]
    [SerializeField] private RectTransform viewport;

    [Tooltip("流す文字（viewport の子。アンカーとピボットは真ん中にする）")]
    [SerializeField] private TextMeshProUGUI boardText;

    [Header("■ 流す文字")]
    [TextArea(2, 5)]
    [SerializeField] private string scrollMessage = "";

    [Tooltip("流れる速さ（1 秒に進む距離）")]
    [SerializeField] private float scrollSpeed = 120f;

    [Tooltip("流れ切ってから、次が出てくるまでの待ち時間（秒）")]
    [SerializeField] private float repeatInterval = 0.5f;

    [Header("■ 固定で出す文字（扉が開いたとき）")]
    [SerializeField] private string fixedMessage = "到着～";

    private bool isFixed = false;
    private Sequence scrollSequence;

    // ================================================
    // 初期化
    // ================================================
    private void OnEnable()
    {
        if (isFixed)
        {
            ApplyFixedMessage();
        }
        else
        {
            StartScroll();
        }
    }

    private void OnDisable()
    {
        StopScroll();
    }

    // ================================================
    // 表示の切り替え
    // ================================================
    /// <summary>
    /// 流すのをやめて、固定の文字を真ん中に表示する（ドアが開いたときのイベントに登録する）
    /// </summary>
    public void ShowFixedMessage()
    {
        isFixed = true;
        StopScroll();
        ApplyFixedMessage();
    }

    private void ApplyFixedMessage()
    {
        if (boardText == null) return;

        boardText.text = fixedMessage;
        SetTextX(0f);
    }

    // ----------------------------------------------------------------
    // 右の枠の外から左の枠の外まで流して、繰り返す
    // ----------------------------------------------------------------
    private void StartScroll()
    {
        StopScroll();
        if (viewport == null || boardText == null || string.IsNullOrEmpty(scrollMessage)) return;

        boardText.text = scrollMessage;

        float textWidth = boardText.GetPreferredValues(scrollMessage).x;
        float edgeX = (viewport.rect.width + textWidth) * 0.5f;
        float duration = edgeX * 2f / Mathf.Max(1f, scrollSpeed);

        SetTextX(edgeX);
        scrollSequence = DOTween.Sequence().SetLink(gameObject);
        scrollSequence.Append(boardText.rectTransform.DOAnchorPosX(-edgeX, duration).SetEase(Ease.Linear));
        scrollSequence.AppendInterval(repeatInterval);
        scrollSequence.SetLoops(-1, LoopType.Restart);
    }

    private void StopScroll()
    {
        if (scrollSequence == null) return;

        scrollSequence.Kill();
        scrollSequence = null;
    }

    private void SetTextX(float x)
    {
        RectTransform rect = boardText.rectTransform;
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
    }
}
