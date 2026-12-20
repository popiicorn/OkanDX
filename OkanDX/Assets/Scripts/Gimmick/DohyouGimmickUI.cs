using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// 土俵のギミックパネル（エピソード9）。
/// 部屋の土俵（Obj_Dohyou_After）をクリックするとパネルが開き、土俵の絵を表示する。
/// ピザ（アイテム）を選んでクリックすると、パネルにピザが出る。
/// ピザはドラッグで動かせて、クリックで回る。土俵の位置と角度に合うとピタッとハマり、それ以降は動かせない。
/// </summary>
public class DohyouGimmickUI : MonoBehaviour
{
    // ================================================
    // インスペクタ設定
    // ================================================
    [Header("■ 画面全体オーバーレイ")]
    [SerializeField] private CanvasGroup overlayCanvasGroup;
    [SerializeField] private float overlayAlpha = 0.99f;

    [Header("■ メインパネル")]
    [SerializeField] private Transform mainPanelTransform;
    [SerializeField] private Button mainCloseButton;

    [Header("■ モーダル表示演出")]
    [SerializeField] private float popupDuration = 0.25f;
    [SerializeField] private float hideDuration = 0.15f;

    [Header("■ ピザを置く")]
    [Tooltip("このアイテムを選んで土俵をクリックすると、パネルにピザが出る")]
    [SerializeField] private string pizzaItemID = "Item_0904";

    [Tooltip("ON: ピザを出したとき、アイテムを持ち物から消す")]
    [SerializeField] private bool removeItemOnPlace = true;

    [Header("■ ピザ")]
    [Tooltip("動かすピザ（メインパネルの子に置く。Anchor・Pivot は中央）。シーンに置いた回転 Z が、ピザが出たときの角度になる")]
    [SerializeField] private RectTransform pizza;

    [Tooltip("ピザが出たときの位置")]
    [SerializeField] private Vector2 pizzaStartPosition = new Vector2(330f, -30f);

    [Tooltip("クリックしたときに回る角度（マイナスで時計回り）")]
    [SerializeField] private float rotateStep = -30f;

    [Tooltip("回るのにかける時間（秒）")]
    [SerializeField] private float rotateDuration = 0.15f;

    [Header("■ ハマる場所")]
    [Tooltip("ハマる位置")]
    [SerializeField] private Vector2 fitPosition = Vector2.zero;

    [Tooltip("ハマる角度（回転 Z）")]
    [SerializeField] private float fitAngle = 0f;

    [Tooltip("ハマる位置からこの距離以内ならハマる")]
    [SerializeField] private float fitDistance = 40f;

    [Tooltip("ハマる位置に吸い付く時間（秒）")]
    [SerializeField] private float fitDuration = 0.15f;

    [Tooltip("ハマったときのメッセージ")]
    [TextArea(2, 5)]
    [SerializeField] private string fitMessage = "ぴったりハマった！";

    [Tooltip("ハマったときに非表示にするオブジェクト")]
    [SerializeField] private GameObject[] hideObjectsOnFit;

    [Tooltip("ハマったときに表示するオブジェクト")]
    [SerializeField] private GameObject[] showObjectsOnFit;

    [Header("■ パネル内のメッセージ")]
    [SerializeField] private GameObject messageWindowObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageStartScale = 0.5f;
    [SerializeField] private float messagePopupDuration = 0.25f;
    [SerializeField] private float messageHideDuration = 0.15f;

    private bool isOpening = false;
    private bool isPizzaPlaced = false;
    private bool isFitted = false;
    private bool isRotating = false;
    private bool canCloseMessage = false;
    private float currentAngle = 0f;
    private float pizzaStartAngle = 0f;
    private Vector2 grabOffset;

    /// <summary>ピザがハマったか</summary>
    public bool IsFitted => isFitted;

    // ================================================
    // 初期化
    // ================================================
    private void Awake()
    {
        if (mainCloseButton != null) mainCloseButton.onClick.AddListener(ClosePanel);

        if (pizza != null)
        {
            DohyouPizza handler = pizza.GetComponent<DohyouPizza>();
            if (handler == null) handler = pizza.gameObject.AddComponent<DohyouPizza>();
            handler.Setup(this);

            // シーンに置いた角度を、ピザが出たときの角度として覚える
            pizzaStartAngle = pizza.localEulerAngles.z;
            pizza.gameObject.SetActive(false);
        }

        // シーンで非表示のまま保存されていて、開くときに初めて Awake が呼ばれた場合は隠さない
        if (!isOpening) HideImmediate();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGroup != null) overlayCanvasGroup.DOKill();
        if (mainPanelTransform != null) mainPanelTransform.DOKill();
        if (messageWindowObject != null) messageWindowObject.transform.DOKill();
        if (pizza != null) pizza.DOKill();
    }

    private void Update()
    {
        if (canCloseMessage && Input.GetMouseButtonDown(0))
        {
            HideMessage();
        }
    }

    // ================================================
    // 土俵をクリックしたとき
    // ================================================
    /// <summary>
    /// 土俵をクリックしたとき：ピザを選んでいればパネルにピザを出す。パネルはいつでも開く
    /// </summary>
    public void OnClickDohyou()
    {
        if (!isPizzaPlaced)
        {
            Item selected = InventoryManager.Instance != null ? InventoryManager.Instance.SelectedItem : null;
            if (selected != null && selected.id == pizzaItemID) PlacePizza();
        }

        OpenPanel();
    }

    // ----
    // ピザをパネルに出す
    // ----
    private void PlacePizza()
    {
        isPizzaPlaced = true;

        if (removeItemOnPlace && InventoryManager.Instance != null) InventoryManager.Instance.RemoveItemByID(pizzaItemID);

        if (pizza == null) return;

        pizza.DOKill();
        pizza.anchoredPosition = pizzaStartPosition;
        currentAngle = pizzaStartAngle;
        pizza.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
        pizza.localScale = Vector3.one;
        pizza.gameObject.SetActive(true);
    }

    // ================================================
    // ピザの操作（DohyouPizza から呼ばれる）
    // ================================================
    /// <summary>
    /// ピザをクリック：回す
    /// </summary>
    public void OnClickPizza()
    {
        if (!CanMovePizza() || isRotating) return;

        isRotating = true;
        currentAngle = Mathf.Repeat(currentAngle + rotateStep, 360f);

        pizza.DOKill();
        pizza.DOLocalRotate(new Vector3(0f, 0f, currentAngle), rotateDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(pizza.gameObject)
            .OnComplete(() =>
            {
                isRotating = false;
                TryFit();
            });
    }

    /// <summary>
    /// ピザのドラッグ開始
    /// </summary>
    public void OnBeginDragPizza(PointerEventData eventData)
    {
        if (!CanMovePizza()) return;

        if (TryGetLocalPoint(eventData, out Vector2 local))
        {
            grabOffset = pizza.anchoredPosition - local;
        }
    }

    /// <summary>
    /// ピザのドラッグ中：指に合わせて動かす（パネルの外には出さない）
    /// </summary>
    public void OnDragPizza(PointerEventData eventData)
    {
        if (!CanMovePizza() || !TryGetLocalPoint(eventData, out Vector2 local)) return;

        pizza.anchoredPosition = ClampToPanel(local + grabOffset);
    }

    /// <summary>
    /// ピザのドラッグ終了：位置と角度が合っていればハマる
    /// </summary>
    public void OnEndDragPizza(PointerEventData eventData)
    {
        if (!CanMovePizza()) return;
        TryFit();
    }

    private bool CanMovePizza()
    {
        return pizza != null && isPizzaPlaced && !isFitted
            && (messageWindowObject == null || !messageWindowObject.activeSelf);
    }

    private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 local)
    {
        local = Vector2.zero;
        RectTransform area = pizza != null ? pizza.parent as RectTransform : null;
        if (area == null) return false;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, eventData.position, eventData.pressEventCamera, out local);
    }

    // ----
    // ピザの中心がパネルの枠から出ないようにする
    // ----
    private Vector2 ClampToPanel(Vector2 position)
    {
        RectTransform area = pizza.parent as RectTransform;
        if (area == null) return position;

        Rect rect = area.rect;
        return new Vector2(
            Mathf.Clamp(position.x, rect.xMin, rect.xMax),
            Mathf.Clamp(position.y, rect.yMin, rect.yMax));
    }

    // ================================================
    // ハマる
    // ================================================
    // ----
    // 位置と角度が合っていればハマる
    // ----
    private void TryFit()
    {
        if (isFitted || pizza == null) return;

        bool isAngleOk = Mathf.Abs(Mathf.DeltaAngle(currentAngle, fitAngle)) < 1f;
        bool isPositionOk = (pizza.anchoredPosition - fitPosition).sqrMagnitude <= fitDistance * fitDistance;
        if (!isAngleOk || !isPositionOk) return;

        isFitted = true;
        currentAngle = fitAngle;

        pizza.DOKill();
        DOTween.Sequence()
            .Append(pizza.DOAnchorPos(fitPosition, fitDuration).SetEase(Ease.OutQuad))
            .Join(pizza.DOLocalRotate(new Vector3(0f, 0f, fitAngle), fitDuration))
            .Append(pizza.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6, 1f))
            .SetUpdate(true)
            .SetLink(pizza.gameObject)
            .OnComplete(() =>
            {
                pizza.localScale = Vector3.one;
                SetActiveAll(hideObjectsOnFit, false);
                SetActiveAll(showObjectsOnFit, true);
                ShowMessage(fitMessage);
            });
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;
        foreach (GameObject obj in objects)
        {
            if (obj != null) obj.SetActive(active);
        }
    }

    // ================================================
    // パネルの開閉
    // ================================================
    /// <summary>
    /// パネルを開く（暗い背景をフェードイン、メインパネルをポヨンと拡大）
    /// </summary>
    public void OpenPanel()
    {
        isOpening = true;
        gameObject.SetActive(true);
        isOpening = false;

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.DOKill();
            overlayCanvasGroup.alpha = 0f;
            overlayCanvasGroup.DOFade(overlayAlpha, popupDuration).SetUpdate(true);
        }

        if (mainPanelTransform != null)
        {
            mainPanelTransform.DOKill();
            mainPanelTransform.gameObject.SetActive(true);
            mainPanelTransform.localScale = Vector3.one * 0.5f;
            mainPanelTransform.DOScale(Vector3.one, popupDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);
        }
    }

    /// <summary>
    /// パネルを閉じる（縮小＋フェードアウト）
    /// </summary>
    public void ClosePanel()
    {
        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.DOKill();
            overlayCanvasGroup.DOFade(0f, hideDuration).SetUpdate(true);
        }

        if (mainPanelTransform != null && mainPanelTransform.gameObject.activeSelf)
        {
            mainPanelTransform.DOKill();
            mainPanelTransform.DOScale(Vector3.one * 0.5f, hideDuration)
                .SetEase(Ease.InBack)
                .SetUpdate(true)
                .OnComplete(HideImmediate);
        }
        else
        {
            HideImmediate();
        }
    }

    /// <summary>
    /// 即時非表示
    /// </summary>
    public void HideImmediate()
    {
        HideMessageImmediate();

        // 回っている途中で閉じたら、回り終わった角度にしておく
        if (pizza != null && isRotating)
        {
            pizza.DOKill();
            pizza.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
            isRotating = false;
        }

        if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;

        if (mainPanelTransform != null)
        {
            mainPanelTransform.localScale = Vector3.zero;
            mainPanelTransform.gameObject.SetActive(false);
        }

        gameObject.SetActive(false);
    }

    // ================================================
    // パネル内のメッセージ（GoldfishGimmickUI と同じ動き）
    // ================================================
    private void ShowMessage(string text)
    {
        if (string.IsNullOrEmpty(text) || messageWindowObject == null) return;

        if (messageText != null) messageText.text = text;

        canCloseMessage = false;
        Transform messageTransform = messageWindowObject.transform;
        messageWindowObject.SetActive(true);
        messageTransform.SetAsLastSibling();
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
