using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ボタンを長押ししている間、一定の間隔でクリックをくり返す（数字の ▲▼ ボタンなど）。
/// 1 回押しただけのときは、ふつうのクリック 1 回になる。
/// </summary>
[RequireComponent(typeof(Button))]
public class HoldRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 長押し")]
    [Tooltip("押してから、くり返しが始まるまでの時間（秒）")]
    [SerializeField] private float holdDelay = 0.4f;

    [Tooltip("くり返す間隔（秒）")]
    [SerializeField] private float repeatInterval = 0.1f;

    private Button button;
    private Coroutine repeatCoroutine;
    private PointerEventData pressEvent;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnDisable()
    {
        StopRepeat();
    }

    // ================================================
    // 押す・離す
    // ================================================
    /// <summary>
    /// 押したとき：少し待ってから、くり返しを始める
    /// </summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !button.interactable) return;

        StopRepeat();
        pressEvent = eventData;
        repeatCoroutine = StartCoroutine(RepeatRoutine());
    }

    /// <summary>
    /// 離したとき：くり返しをやめる
    /// </summary>
    public void OnPointerUp(PointerEventData eventData)
    {
        StopRepeat();
    }

    /// <summary>
    /// ボタンの外に出たとき：くり返しをやめる
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        StopRepeat();
    }

    // ----
    // 一定の間隔でクリックをくり返す
    // ----
    private IEnumerator RepeatRoutine()
    {
        yield return new WaitForSecondsRealtime(holdDelay);

        // くり返しが始まったら、離したときのふつうのクリックは起こさない（1 回多く進まないように）
        if (pressEvent != null) pressEvent.eligibleForClick = false;

        while (true)
        {
            if (button.interactable) button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, repeatInterval));
        }
    }

    private void StopRepeat()
    {
        if (repeatCoroutine != null) StopCoroutine(repeatCoroutine);
        repeatCoroutine = null;
        pressEvent = null;
    }
}
