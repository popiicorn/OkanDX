using System.Collections;
using UnityEngine;

/// <summary>
/// 登録したオブジェクトを 1 つずつ順番に表示して、くり返す（パラパラ漫画のようなアニメ）。
/// 例: 2 枚のダンスの絵を交互に表示する。切り替える絵の親オブジェクトに付ける。
/// </summary>
public class AlternateObjects : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 順番に表示するオブジェクト")]
    [Tooltip("上から順に 1 つだけ表示され、最後まで行くと最初に戻る")]
    [SerializeField] private GameObject[] objects;

    [Tooltip("切り替える間隔（秒）。小さいほど速い")]
    [SerializeField] private float interval = 0.4f;

    // ================================================
    // 表示・非表示
    // ================================================
    private void OnEnable()
    {
        if (objects == null || objects.Length == 0) return;
        StartCoroutine(PlayLoop());
    }

    private IEnumerator PlayLoop()
    {
        int index = 0;
        while (true)
        {
            Show(index);
            yield return new WaitForSeconds(Mathf.Max(0.02f, interval));

            // 押している途中で絵が切り替わるとクリックにならないので、離すまで待つ
            while (Input.GetMouseButton(0)) yield return null;

            index = (index + 1) % objects.Length;
        }
    }

    private void Show(int index)
    {
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] != null) objects[i].SetActive(i == index);
        }
    }
}
