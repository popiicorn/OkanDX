using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// アイテム詳細パネルの絵をえんぴつでこすると、隠れた文字が浮かび上がるギミック。
/// 例: えんぴつを選んでメモの詳細を開き、絵の上をドラッグすると、こすったところに薄い跡と隠れた文字が出る。
/// 隠れた文字が指定の割合まで出たら、残りも全部出してメッセージを表示する。
/// こすった状態は、パネルを閉じても残る。ItemDetailUI と同じ GameObject に付ける。
/// </summary>
public class DetailPencilRubGimmick : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ アイテム")]
    [Tooltip("このアイテムの詳細を表示しているときだけ動く")]
    [SerializeField] private string detailItemID = "Item_1007";

    [Tooltip("このアイテムを選んでいるときだけこすれる（使っても消えない）")]
    [SerializeField] private string requiredItemID = "Item_1001";

    [Header("■ 絵")]
    [Tooltip("隠れた文字の絵（文字以外が透明で、詳細の絵と同じ大きさのもの）")]
    [SerializeField] private Sprite hiddenSprite;

    [Tooltip("跡と文字を描く RawImage（詳細の絵の子に、同じ大きさで重ねる）")]
    [SerializeField] private RawImage rubImage;

    [Header("■ こすり方")]
    [Tooltip("こすれる太さ（半径。パネル上の UI 座標の単位）")]
    [SerializeField] private float brushRadius = 28f;

    [Tooltip("完成とみなす、隠れた文字が出た割合（0〜1）。0.9 = 90%")]
    [Range(0.1f, 1f)]
    [SerializeField] private float completeRatio = 0.9f;

    [Header("■ えんぴつの跡")]
    [Tooltip("跡の色（アルファは一番濃いところの濃さ）")]
    [SerializeField] private Color rubColor = new Color(0.35f, 0.35f, 0.38f, 0.4f);

    [Tooltip("跡のざらつき（0 = 均一な色、1 = かすれが強い）")]
    [Range(0f, 1f)]
    [SerializeField] private float grainStrength = 0.7f;

    [Header("■ カーソル")]
    [Tooltip("えんぴつの絵。Pivot の位置がマウスの先端になる")]
    [SerializeField] private Image cursorImage;

    [Header("■ 全部出たとき")]
    [Tooltip("パネル内に出すメッセージ。画面のどこかをクリックすると消える")]
    [TextArea(2, 5)]
    [SerializeField] private string completedMessage = "動物の名前が出てきた！";

    [Header("■ パネル内のメッセージ")]
    [Tooltip("メッセージウィンドウのルート（ItemDetailPanel の MessageWindow）")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    // ================================================
    // 内部状態
    // ================================================
    /// <summary>文字が出たとみなす、こすった濃さ</summary>
    private const byte REVEALED_STRENGTH = 128;

    /// <summary>隠れた文字として数える不透明度</summary>
    private const byte INK_ALPHA = 128;

    private Texture2D rubTexture;
    private Color32[] inkPixels;      // 隠れた文字の絵
    private Color32[] outputPixels;   // 画面に出す絵（跡＋文字）
    private byte[] strengths;         // こすった濃さ（0〜255）
    private int inkPixelCount = 0;
    private int revealedPixelCount = 0;

    private bool isCompleted = false;
    private bool isRubbing = false;
    private bool isCursorShown = false;
    private bool canCloseMessage = false;
    private Vector2 lastPixel;
    private RectTransform cursorRect;
    private RectTransform cursorParentRect;

    /// <summary>全部出たか</summary>
    public bool IsCompleted => isCompleted;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (cursorImage != null)
        {
            cursorImage.raycastTarget = false;
            cursorRect = cursorImage.rectTransform;
            cursorParentRect = cursorRect.parent as RectTransform;
            cursorImage.gameObject.SetActive(false);
        }

        if (rubImage != null) rubImage.raycastTarget = false;
    }

    private void OnEnable()
    {
        // 詳細パネルが開かれるたびに、表示中のアイテムに合わせて出し分ける
        bool isTarget = IsTargetDetailShown();
        if (isTarget) InitializeTexture();
        if (rubImage != null) rubImage.gameObject.SetActive(isTarget && rubTexture != null);
    }

    private void OnDisable()
    {
        isRubbing = false;
        SetCursorShown(false);
        HideMessageImmediate();
    }

    private void OnDestroy()
    {
        SetCursorShown(false);
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (rubTexture != null) Destroy(rubTexture);
    }

    // ----
    // 隠れた文字の絵を読み込み、透明な描画用テクスチャを作る（初めて開いたときだけ）
    // ----
    private void InitializeTexture()
    {
        if (rubTexture != null) return;

        if (hiddenSprite == null || rubImage == null)
        {
            Debug.LogWarning("[DetailPencilRubGimmick] hiddenSprite または rubImage が設定されていません。");
            return;
        }

        // Read/Write が無効の絵でも読めるよう、RenderTexture 経由でピクセルを取得する
        Texture2D source = hiddenSprite.texture;
        Rect sourceRect = hiddenSprite.rect;
        int width = Mathf.RoundToInt(sourceRect.width);
        int height = Mathf.RoundToInt(sourceRect.height);

        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, rt);
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = rt;

        rubTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        rubTexture.wrapMode = TextureWrapMode.Clamp;
        rubTexture.ReadPixels(new Rect(sourceRect.x, sourceRect.y, width, height), 0, 0);

        RenderTexture.active = prevActive;
        RenderTexture.ReleaseTemporary(rt);

        inkPixels = rubTexture.GetPixels32();
        outputPixels = new Color32[inkPixels.Length];
        strengths = new byte[inkPixels.Length];

        foreach (Color32 pixel in inkPixels)
        {
            if (pixel.a >= INK_ALPHA) inkPixelCount++;
        }

        ApplyTexture();
        rubImage.texture = rubTexture;
        rubImage.color = Color.white;
    }

    // ================================================
    // 条件
    // ================================================
    private bool IsTargetDetailShown()
    {
        return ItemDetailUI.Instance != null
            && ItemDetailUI.Instance.CurrentItem != null
            && ItemDetailUI.Instance.CurrentItem.id == detailItemID;
    }

    // ----
    // えんぴつを選んで対象の詳細を開いていて、まだ全部出ていないか
    // ----
    private bool CanRub()
    {
        if (isCompleted || rubTexture == null || rubImage == null || !rubImage.isActiveAndEnabled) return false;

        Item selected = InventoryManager.Instance != null ? InventoryManager.Instance.SelectedItem : null;
        return selected != null && selected.id == requiredItemID;
    }

    private Camera GetEventCamera()
    {
        Canvas canvas = rubImage.canvas != null ? rubImage.canvas.rootCanvas : null;
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
        return canvas.worldCamera;
    }

    // ================================================
    // 毎フレームの処理（カーソル・こする・メッセージ）
    // ================================================
    private void Update()
    {
        if (canCloseMessage && Input.GetMouseButtonDown(0)) HideMessage();

        bool canRubHere = CanRub() &&
            RectTransformUtility.RectangleContainsScreenPoint(rubImage.rectTransform, Input.mousePosition, GetEventCamera());

        SetCursorShown(canRubHere);
        if (!canRubHere)
        {
            isRubbing = false;
            return;
        }

        FollowMouse();

        if (Input.GetMouseButton(0))
        {
            RubAt(Input.mousePosition);
        }
        else
        {
            isRubbing = false;
        }
    }

    // ================================================
    // カーソル
    // ================================================
    private void SetCursorShown(bool shown)
    {
        if (cursorImage == null || isCursorShown == shown) return;

        isCursorShown = shown;
        cursorImage.gameObject.SetActive(shown);
        Cursor.visible = !shown;
    }

    private void FollowMouse()
    {
        if (cursorRect == null || cursorParentRect == null) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cursorParentRect, Input.mousePosition, GetEventCamera(), out Vector2 local))
        {
            cursorRect.localPosition = local;
        }
    }

    // ================================================
    // こする
    // ================================================
    private void RubAt(Vector2 screenPos)
    {
        RectTransform rubRect = rubImage.rectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rubRect, screenPos, GetEventCamera(), out Vector2 local)) return;

        Rect rect = rubRect.rect;
        Vector2 pixel = new Vector2(
            (local.x - rect.x) / rect.width * rubTexture.width,
            (local.y - rect.y) / rect.height * rubTexture.height);

        RubLine(isRubbing ? lastPixel : pixel, pixel, brushRadius / rect.width * rubTexture.width);
        isRubbing = true;
        lastPixel = pixel;
    }

    // ----
    // 前回の位置から今の位置まで、線でつないでこする
    // ----
    private void RubLine(Vector2 from, Vector2 to, float radius)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / Mathf.Max(1f, radius * 0.25f)));

        bool changed = false;
        for (int i = 1; i <= steps; i++)
        {
            changed |= RubCircle(Vector2.Lerp(from, to, (float)i / steps), radius);
        }
        if (!changed) return;

        ApplyTexture();

        if (inkPixelCount > 0 && (float)revealedPixelCount / inkPixelCount >= completeRatio) Complete();
    }

    // ----
    // 円の範囲をこする（ふちに近いほど薄い）。1 ピクセルでも変わったら true
    // ----
    private bool RubCircle(Vector2 center, float radius)
    {
        int width = rubTexture.width;
        int height = rubTexture.height;
        int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(center.x + radius));
        int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(center.y + radius));
        float edgeWidth = Mathf.Max(1f, radius * 0.4f);
        bool changed = false;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                if (distance >= radius) continue;

                byte strength = (byte)(Mathf.Clamp01((radius - distance) / edgeWidth) * 255f);
                int index = y * width + x;
                byte previous = strengths[index];
                if (strength <= previous) continue;

                strengths[index] = strength;
                if (previous < REVEALED_STRENGTH && strength >= REVEALED_STRENGTH && inkPixels[index].a >= INK_ALPHA)
                {
                    revealedPixelCount++;
                }
                outputPixels[index] = ComposePixel(x, y, index, strength / 255f);
                changed = true;
            }
        }

        return changed;
    }

    // ----
    // えんぴつの跡の上に、隠れた文字を重ねた色を作る
    // ----
    private Color32 ComposePixel(int x, int y, int index, float inkRatio)
    {
        // 斜めの筋と細かい粒で、紙をこすったような濃淡をつける
        float streak = Mathf.PerlinNoise((x + y) * 0.03f, (x - y) * 0.3f + 500f);
        float grain = Mathf.PerlinNoise(x * 0.7f + 100f, y * 0.7f + 100f);
        float density = Mathf.Lerp(1f, Mathf.Clamp01(streak * 0.9f + grain * 0.6f - 0.15f), grainStrength);
        float rubAlpha = rubColor.a * density * (strengths[index] / 255f);

        Color ink = inkPixels[index];
        float inkAlpha = ink.a * inkRatio;
        float alpha = inkAlpha + rubAlpha * (1f - inkAlpha);
        if (alpha <= 0f) return new Color32(0, 0, 0, 0);

        Color result = (ink * inkAlpha + rubColor * (rubAlpha * (1f - inkAlpha))) / alpha;
        result.a = alpha;
        return result;
    }

    private void ApplyTexture()
    {
        rubTexture.SetPixels32(outputPixels);
        rubTexture.Apply(false);
    }

    // ================================================
    // 全部出たとき
    // ================================================
    private void Complete()
    {
        if (isCompleted) return;
        isCompleted = true;
        isRubbing = false;
        SetCursorShown(false);

        // こすり残した文字も全部出す
        int width = rubTexture.width;
        for (int i = 0; i < inkPixels.Length; i++)
        {
            if (inkPixels[i].a > 0) outputPixels[i] = ComposePixel(i % width, i / width, i, 1f);
        }
        ApplyTexture();

        ShowMessage(completedMessage);
    }

    // ================================================
    // パネル内のメッセージ（DetailLayerGimmick と同じ動き）
    // ================================================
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
