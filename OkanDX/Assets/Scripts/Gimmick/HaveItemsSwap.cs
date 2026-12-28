using UnityEngine;

/// <summary>
/// 登録したアイテムを全部持っている状態でクリックすると、オブジェクトの表示を切り替える（ドアを開けるなど）。
/// アイテムを選んでいる必要はない。足りないときは ClickableObject の通常の処理（メッセージなど）になる。
/// ClickableObject と同じオブジェクトに付ける。
/// </summary>
[RequireComponent(typeof(ClickableObject))]
public class HaveItemsSwap : MonoBehaviour, IClickInterceptor
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 必要なアイテム")]
    [Tooltip("全部持っていると切り替わるアイテムの ID")]
    [SerializeField] private string[] requiredItemIDs;

    [Tooltip("切り替えたときに、必要なアイテムを持ち物から消すか")]
    [SerializeField] private bool consumeItems = false;

    [Header("■ 切り替え")]
    [Tooltip("非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjects;

    [Tooltip("表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjects;

    [Tooltip("切り替えたときのメッセージ（空なら出さない）")]
    [TextArea(2, 5)]
    [SerializeField] private string successMessage;

    private bool isDone = false;

    // ================================================
    // クリック処理（ClickableObject から呼ばれる）
    // ================================================
    /// <summary>
    /// 必要なアイテムを全部持っていれば、表示を切り替える
    /// </summary>
    public bool TryInterceptClick()
    {
        if (isDone || !HasAllItems()) return false;
        isDone = true;

        if (consumeItems)
        {
            foreach (string id in requiredItemIDs)
            {
                InventoryManager.Instance.RemoveItemByID(id);
            }
        }

        if (!string.IsNullOrEmpty(successMessage) && MessageUI.Instance != null)
        {
            MessageUI.Instance.ShowMessage(successMessage);
        }

        SetActiveAll(hideObjects, false);
        SetActiveAll(showObjects, true);
        return true;
    }

    private bool HasAllItems()
    {
        if (InventoryManager.Instance == null || requiredItemIDs == null || requiredItemIDs.Length == 0) return false;

        foreach (string id in requiredItemIDs)
        {
            if (!InventoryManager.Instance.HasItem(id)) return false;
        }

        return true;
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
