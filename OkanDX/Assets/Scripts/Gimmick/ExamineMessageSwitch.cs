using UnityEngine;

/// <summary>
/// 指定したオブジェクトが表示されている間だけ、クリックしたときのメッセージを別のものに変える。
/// 例: 机にケーキが出たあとは、息子のメッセージが変わる。
/// ClickableObject と同じオブジェクトに付ける。表示されていないときは ClickableObject の通常の処理（元のメッセージ）になる。
/// </summary>
[RequireComponent(typeof(ClickableObject))]
public class ExamineMessageSwitch : MonoBehaviour, IClickInterceptor
{
    [Header("■ メッセージを変える条件")]
    [Tooltip("このオブジェクトが表示されている間、下のメッセージに変わる")]
    [SerializeField] private GameObject watchObject;

    [Tooltip("変わったあとのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string switchedMessage;

    /// <summary>
    /// 条件のオブジェクトが表示されていれば、変わったあとのメッセージを出す
    /// </summary>
    public bool TryInterceptClick()
    {
        if (watchObject == null || !watchObject.activeSelf) return false;
        if (string.IsNullOrEmpty(switchedMessage) || MessageUI.Instance == null) return false;

        MessageUI.Instance.ShowMessage(switchedMessage);
        return true;
    }
}
