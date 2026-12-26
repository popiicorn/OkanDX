using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

/// <summary>
/// このオブジェクトが表示された瞬間に、指定した RectTransform（部屋の View など）をガガッと揺らす。
/// 指定したアイテムを選んだ状態でこのオブジェクトをクリックしたときも揺らせる（ClickableObject の処理はそのまま行われる）。
/// 揺れは位置への「上乗せ」で動かすので、揺れている途中で View の切り替え（スライド）が起きても位置がずれない。
/// </summary>
public class ShakeTargetOnEnable : MonoBehaviour, IPointerClickHandler
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 揺らす対象")]
    [Tooltip("揺らす RectTransform（例: View_2）。UI を揺らしたくないときは部屋の View を指定する")]
    [SerializeField] private RectTransform target;

    [Header("■ 揺れの設定")]
    [Tooltip("揺れる時間（秒）")]
    [SerializeField] private float duration = 0.5f;

    [Tooltip("揺れる幅（ピクセル）")]
    [SerializeField] private Vector2 strength = new Vector2(30f, 30f);

    [Tooltip("揺れの細かさ（大きいほど激しく小刻みに揺れる）")]
    [SerializeField] private int vibrato = 40;

    [Tooltip("揺れる方向のばらつき（0〜180）")]
    [Range(0f, 180f)]
    [SerializeField] private float randomness = 90f;

    [Tooltip("揺れ始めるまでの待ち時間（秒）")]
    [SerializeField] private float delay = 0f;

    [Header("■ 傾き（首振り）で揺らす")]
    [Tooltip("ON にすると、位置ではなく左右に傾けてカタカタ揺らす（揺れる時間は上の「揺れる時間」を使う）")]
    [SerializeField] private bool tiltMode = false;

    [Tooltip("最初に傾く角度（度）。だんだん小さくなって止まる")]
    [SerializeField] private float tiltAngle = 6f;

    [Tooltip("左右に傾く回数")]
    [SerializeField] private int tiltCount = 4;

    [Tooltip("ON: 下の端を中心に傾く（置いてある物がカタカタ揺れる感じ） / OFF: Pivot を中心に傾く")]
    [SerializeField] private bool tiltAroundBottom = true;

    [Header("■ 表示されたときに揺らす")]
    [Tooltip("ON にすると、このオブジェクトが表示された瞬間に揺らす")]
    [SerializeField] private bool shakeOnEnable = true;

    [Tooltip("ON にすると、表示されたときに揺らすのは最初の 1 回だけ（部屋を移動して戻ってきたときなどは揺らさない）")]
    [SerializeField] private bool shakeOnEnableOnlyOnce = false;

    [Header("■ クリックでも揺らす")]
    [Tooltip("このアイテムを選んだ状態でクリックしたときにも揺らす（空ならクリックでは揺らさない）")]
    [SerializeField] private string shakeOnClickItemID = "";

    [Tooltip("ON にすると、アイテムを選んでいなくても、クリックするたびに揺らす")]
    [SerializeField] private bool shakeOnAnyClick = false;

    private Tween shakeTween;
    private Vector3 currentOffset;
    private float currentTilt;
    private bool hasShakenOnEnable = false;

    // ================================================
    // 表示・非表示
    // ================================================
    private void OnEnable()
    {
        if (!shakeOnEnable) return;
        if (shakeOnEnableOnlyOnce && hasShakenOnEnable) return;

        hasShakenOnEnable = true;
        PlayShake();
    }

    private void OnDisable()
    {
        StopShake();
    }

    // ================================================
    // クリック
    // ================================================
    /// <summary>
    /// 「クリックするたびに揺らす」が ON か、指定したアイテムを選んでいれば揺らす
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (!enabled) return;

        if (shakeOnAnyClick)
        {
            PlayShake();
            return;
        }

        if (string.IsNullOrEmpty(shakeOnClickItemID) || InventoryManager.Instance == null) return;

        Item selected = InventoryManager.Instance.SelectedItem;
        if (selected != null && selected.id == shakeOnClickItemID) PlayShake();
    }

    /// <summary>
    /// 対象を揺らす
    /// </summary>
    public void PlayShake()
    {
        if (target == null) return;

        StopShake();

        if (tiltMode)
        {
            PlayTilt();
            return;
        }

        shakeTween = DOTween.Shake(
                () => currentOffset,
                offset =>
                {
                    // 前回の揺れを取り除いてから、今回の揺れを上乗せする
                    target.anchoredPosition += (Vector2)(offset - currentOffset);
                    currentOffset = offset;
                },
                duration,
                new Vector3(strength.x, strength.y, 0f),
                vibrato,
                randomness,
                true)
            .SetDelay(delay)
            .SetLink(gameObject)
            .OnComplete(RemoveOffset);
    }

    // ----
    // 揺れを止めて、上乗せした分を元に戻す
    // ----
    private void StopShake()
    {
        if (shakeTween != null) shakeTween.Kill();
        shakeTween = null;
        RemoveOffset();
    }

    private void RemoveOffset()
    {
        if (target != null)
        {
            target.anchoredPosition -= (Vector2)currentOffset;
            ApplyTilt(0f);
        }
        currentOffset = Vector3.zero;
        currentTilt = 0f;
    }

    // ================================================
    // 傾き（首振り）
    // ================================================
    // ----
    // 左右に交互に傾けて、だんだん小さくして止める
    // ----
    private void PlayTilt()
    {
        int count = Mathf.Max(1, tiltCount);
        float segment = duration / (count + 1);

        var sequence = DOTween.Sequence();
        for (int i = 0; i < count; i++)
        {
            float sign = (i % 2 == 0) ? 1f : -1f;
            float angle = tiltAngle * (1f - (float)i / count) * sign;
            sequence.Append(DOTween.To(() => currentTilt, ApplyTilt, angle, segment).SetEase(Ease.InOutSine));
        }
        sequence.Append(DOTween.To(() => currentTilt, ApplyTilt, 0f, segment).SetEase(Ease.InOutSine));

        shakeTween = sequence
            .SetDelay(delay)
            .SetLink(gameObject)
            .OnComplete(RemoveOffset);
    }

    // ----
    // 今の傾きとの差だけ回す（下の端を中心にするときは位置も合わせる）
    // ----
    private void ApplyTilt(float angle)
    {
        if (target == null) return;

        float delta = angle - currentTilt;
        if (Mathf.Approximately(delta, 0f)) return;

        Quaternion rotation = Quaternion.Euler(0f, 0f, delta);

        if (tiltAroundBottom)
        {
            // Pivot から下の端の中央までの向き（親の座標）を回転させて、回った分だけ位置をずらす
            Rect rect = target.rect;
            Vector3 toBottom = new Vector3((0.5f - target.pivot.x) * rect.width, -target.pivot.y * rect.height, 0f);
            Vector3 toBottomInParent = target.localRotation * Vector3.Scale(toBottom, target.localScale);
            target.anchoredPosition += (Vector2)(toBottomInParent - rotation * toBottomInParent);
        }

        target.localRotation = rotation * target.localRotation;
        currentTilt = angle;
    }
}
