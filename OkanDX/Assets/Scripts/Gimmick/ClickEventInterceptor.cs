using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// クリックされたら、インスペクタで登録したイベント（パネルを開くなど）を呼ぶ。
/// ClickableObject と同じオブジェクトに付ける。ClickableObject の通常の処理（メッセージ表示など）は行われず、押した演出だけ出る。
/// </summary>
[RequireComponent(typeof(ClickableObject))]
public class ClickEventInterceptor : MonoBehaviour, IClickInterceptor
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ クリックしたときに呼ぶ処理")]
    [Tooltip("例: ToasterGimmickUI.OpenPanel")]
    [SerializeField] private UnityEvent onClick = new UnityEvent();

    // ================================================
    // クリック処理（ClickableObject から呼ばれる）
    // ================================================
    /// <summary>
    /// 登録したイベントを呼ぶ（コンポーネントが無効のときは何もせず、ほかの処理に任せる）
    /// </summary>
    public bool TryInterceptClick()
    {
        if (!enabled) return false;

        onClick.Invoke();
        return true;
    }
}
