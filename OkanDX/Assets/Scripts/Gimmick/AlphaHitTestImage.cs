using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Image の透明な部分をクリックに反応させないようにする（絵が描かれている部分だけクリックできる）。
/// 使うには、絵（Sprite）の読み込み設定で Read/Write をオンにしておく。オフの絵では何もしない（四角い範囲すべてが反応する）。
/// </summary>
[RequireComponent(typeof(Image))]
public class AlphaHitTestImage : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Tooltip("この不透明度より薄い部分はクリックに反応しない（0〜1）")]
    [Range(0f, 1f)]
    [SerializeField] private float alphaThreshold = 0.1f;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        Image image = GetComponent<Image>();
        if (image.sprite == null || image.sprite.texture == null) return;

        if (!image.sprite.texture.isReadable)
        {
            Debug.LogWarning($"[AlphaHitTestImage] {image.sprite.name} の Read/Write がオフなので、透明部分もクリックに反応します。");
            return;
        }

        image.alphaHitTestMinimumThreshold = alphaThreshold;
    }
}
