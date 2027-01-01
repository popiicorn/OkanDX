using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ゲームが始まった瞬間に、登録したオブジェクトを表示（アクティブ）にする。
/// ItemDetailPanel や HintModalUI などのパネルは、エディタでは作業の邪魔なので非表示にしておきたいが、
/// 実行時は一度表示されないと初期化（Instance の登録）が行われず、開けなくなる。
/// これを各シーンの Canvas などに付けておけば、エディタでは非表示のまま作業でき、実行時は必ず初期化される
/// （パネル側は初期化のあと、自分で隠れる）。
/// </summary>
[DefaultExecutionOrder(-10000)]
public class ActivateOnPlay : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 実行時に表示するオブジェクト")]
    [Tooltip("ゲーム開始時に表示（アクティブ）にするオブジェクト。右上のメニュー「シーンのパネルを自動で登録」で集められる")]
    [SerializeField] private GameObject[] targets;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (targets == null) return;

        foreach (var target in targets)
        {
            if (target != null && !target.activeSelf) target.SetActive(true);
        }
    }

    // ================================================
    // エディタ用
    // ================================================
    /// <summary>
    /// このシーンにあるパネル（詳細・ヒント・終了確認・各ギミック）を登録欄に集める
    /// </summary>
    [ContextMenu("シーンのパネルを自動で登録")]
    private void CollectPanels()
    {
        var found = new List<GameObject>();

        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                if (!IsPanel(behaviour)) continue;
                if (!found.Contains(behaviour.gameObject)) found.Add(behaviour.gameObject);
            }
        }

        targets = found.ToArray();

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log($"[ActivateOnPlay] {targets.Length} 個のパネルを登録しました。");
    }

    // ----
    // 開くときに初期化が必要なパネルか
    // ----
    private static bool IsPanel(MonoBehaviour behaviour)
    {
        return behaviour is ItemDetailUI
            || behaviour is HintModalUI
            || behaviour is ExitConfirmModal
            || behaviour is PictureMatchGimmickUI
            || behaviour is RadioGimmickUI
            || behaviour is ScratchPaintGimmickUI
            || behaviour is ToasterGimmickUI
            || behaviour is RiceCookerGimmickUI
            || behaviour is BreakerGimmickUI
            || behaviour is BarrelGimmickUI
            || behaviour is GoldfishGimmickUI
            || behaviour is DohyouGimmickUI
            || behaviour is ClockGimmickUI
            || behaviour is NazonazoGimmickUI
            || behaviour is StationMapGimmickUI;
    }
}
