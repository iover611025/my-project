using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace X
{
    /// <summary>
    /// 掛在「燈泡」（觸發器）上。
    /// 點擊燈泡後，會尋找場景中所有 FlagMarker 物件，
    /// 並開啟帶有 FlagMarker 的物件；再次點擊則關閉這些物件。
    /// 開啟期間會鎖定玩家互動（UIPanelManager.IsBlockingInput），僅保留此觸發器可點擊。
    ///
    /// 使用方式：
    ///   1. 將此腳本掛在燈泡物件上（需有 Image 元件）。
    ///   2. 場景中所有要被標記的物件掛上 FlagMarker 腳本。
    ///   3. 點擊燈泡即可切換顯示模式（預設為 Toggle）。
    ///      若想用外部 OnClick() 控制，也可呼叫 Reveal() / Hide() / ToggleReveal()。
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class FlagRevealTrigger : MonoBehaviour, IPointerClickHandler
    {
        [Header("搜尋範圍")]
        [Tooltip("要搜尋 FlagMarker 的根物件。留空則搜尋全場景（FindObjectsOfType）。")]
        [SerializeField] private Transform searchRoot;

        [Header("燈泡行為")]
        [Tooltip("點擊燈泡時的行為：Toggle（切換）、RevealOnly（只開）、HideOnly（只關）。")]
        [SerializeField] private TriggerMode mode = TriggerMode.Toggle;

        [Tooltip("燈泡初始是否處於顯示模式。")]
        [SerializeField] private bool startRevealed = false;

        [Header("自動關閉設定")]
        [Tooltip("當更換大場景或小場景（房間）時，自動關閉顯示模式。")]
        [SerializeField] private bool autoCloseOnSceneChange = true;

        [Tooltip("當點擊其他區域時，自動關閉顯示模式。")]
        [SerializeField] private bool autoCloseOnObjectClick = true;

        [Header("圖示同步（選填）")]
        [Tooltip("搭配使用的 ImageToggleOnClick；留空時會自動抓取同物件上的元件。")]
        [SerializeField] private ImageToggleOnClick imageToggle;

        [Header("物品欄連動（選填）")]
        [Tooltip("開啟 Reveal 時若物品欄處於展開狀態則自動收合；留空時會自動搜尋場景中的 InventoryUI。")]
        [SerializeField] private InventoryUI inventoryUI;

        public enum TriggerMode { Toggle, RevealOnly, HideOnly }

        private bool _isRevealed;
        private bool _isBlockingInput;
        private bool _didSetBlockingInput;
        private bool _isHandlingPointerClick;
        private GameObject _raycastBlocker;
        private Canvas _triggerCanvas;
        private bool _addedTriggerCanvas;
        private bool _addedTriggerRaycaster;
        private bool _prevOverrideSorting;
        private int _prevSortingOrder;
        private string _prevSortingLayerName;
        private bool _hasRecordedRoomUI;
        private int _lastBigSceneIndex;
        private int _lastRoomIndex;
        private bool _hasRecordedBigSceneManager;
        private int _lastBigSceneManagerId;
        private int _lastBigSceneManagerRoomIndex;
        private readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();

        // ────────────────────────────────────────────────────────────
        // Unity 生命週期
        // ────────────────────────────────────────────────────────────

        private void Awake()
        {
            if (imageToggle == null)
                TryGetComponent(out imageToggle);
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SetInputBlocked(false);
        }

        private void Start()
        {
            _isRevealed = startRevealed;
            if (_isRevealed)
            {
                RecordCurrentSceneState();
                CollapseInventoryIfExpanded();
            }
            BroadcastReveal(_isRevealed);
            SetInputBlocked(_isRevealed);
            SyncImageToggle(_isRevealed);
        }

        private void Update()
        {
            if (!_isRevealed) return;

            if (autoCloseOnSceneChange && HasSceneOrRoomChanged())
            {
                Hide();
                return;
            }

            if (autoCloseOnObjectClick && Input.GetMouseButtonDown(0) && IsClickingOtherObject())
            {
                Hide();
            }
        }

        private void LateUpdate()
        {
            if (imageToggle != null && imageToggle.IsUsingSecond != _isRevealed)
                imageToggle.SetUsingSecond(_isRevealed);
        }

        // ────────────────────────────────────────────────────────────
        // IPointerClickHandler：點擊燈泡
        // ────────────────────────────────────────────────────────────

        public void OnPointerClick(PointerEventData eventData)
        {
            _isHandlingPointerClick = true;
            switch (mode)
            {
                case TriggerMode.Toggle:     ToggleReveal(); break;
                case TriggerMode.RevealOnly: Reveal();       break;
                case TriggerMode.HideOnly:   Hide();         break;
            }
            _isHandlingPointerClick = false;
        }

        // ────────────────────────────────────────────────────────────
        // 公開方法：供 OnClick() / UnityEvent 呼叫
        // ────────────────────────────────────────────────────────────

        /// <summary>開啟顯示模式：開啟所有帶有 FlagMarker 的物件並鎖定玩家互動。</summary>
        public void Reveal()
        {
            _isRevealed = true;
            RecordCurrentSceneState();
            CollapseInventoryIfExpanded();
            BroadcastReveal(true);
            SetInputBlocked(true);
            if (!_isHandlingPointerClick)
                SyncImageToggle(true);
        }

        /// <summary>關閉顯示模式：關閉所有帶有 FlagMarker 的物件並解除玩家互動鎖定。</summary>
        public void Hide()
        {
            _isRevealed = false;
            BroadcastReveal(false);
            SetInputBlocked(false);
            if (!_isHandlingPointerClick)
                SyncImageToggle(false);
        }

        /// <summary>切換顯示模式。</summary>
        public void ToggleReveal()
        {
            _isRevealed = !_isRevealed;
            if (_isRevealed)
            {
                RecordCurrentSceneState();
                CollapseInventoryIfExpanded();
            }
            BroadcastReveal(_isRevealed);
            SetInputBlocked(_isRevealed);
            if (!_isHandlingPointerClick)
                SyncImageToggle(_isRevealed);
        }

        /// <summary>查詢目前是否處於顯示模式。</summary>
        public bool IsRevealed => _isRevealed;

        // ────────────────────────────────────────────────────────────
        // 內部方法
        // ────────────────────────────────────────────────────────────

        /// <summary>將顯示狀態套用至所有帶有 FlagMarker 的物件。</summary>
        private void BroadcastReveal(bool active)
        {
            FlagMarker[] markers = searchRoot != null
                ? searchRoot.GetComponentsInChildren<FlagMarker>(includeInactive: true)
                : FindObjectsByType<FlagMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (FlagMarker marker in markers)
                marker.SetRevealActive(active);
        }

        private void CollapseInventoryIfExpanded()
        {
            if (inventoryUI == null)
                inventoryUI = FindFirstObjectByType<InventoryUI>();

            if (inventoryUI != null)
                inventoryUI.CollapseIfExpanded();
        }

        private void SetInputBlocked(bool blocked)
        {
            if (_isBlockingInput == blocked) return;

            _isBlockingInput = blocked;
            if (UIPanelManager.Instance != null)
            {
                if (blocked)
                {
                    if (!UIPanelManager.Instance.IsBlockingInput)
                    {
                        UIPanelManager.Instance.IsBlockingInput = true;
                        _didSetBlockingInput = true;
                    }
                    else
                    {
                        _didSetBlockingInput = false;
                    }
                }
                else if (_didSetBlockingInput)
                {
                    UIPanelManager.Instance.IsBlockingInput = false;
                    _didSetBlockingInput = false;
                }
            }

            SetRaycastBlockerActive(blocked);
        }

        private void SetRaycastBlockerActive(bool active)
        {
            if (active)
            {
                EnsureRaycastBlocker();
                ElevateTriggerAboveBlocker(true);
                if (_raycastBlocker != null)
                    _raycastBlocker.SetActive(true);
            }
            else
            {
                if (_raycastBlocker != null)
                    _raycastBlocker.SetActive(false);
                ElevateTriggerAboveBlocker(false);
            }
        }

        private void EnsureRaycastBlocker()
        {
            if (_raycastBlocker != null) return;

            Canvas rootCanvas = GetComponentInParent<Canvas>();
            Transform parent = rootCanvas != null ? rootCanvas.rootCanvas.transform : transform.parent;

            _raycastBlocker = new GameObject("FlagRevealRaycastBlocker", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            _raycastBlocker.transform.SetParent(parent, false);

            RectTransform rect = _raycastBlocker.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Canvas blockerCanvas = _raycastBlocker.GetComponent<Canvas>();
            blockerCanvas.overrideSorting = true;
            blockerCanvas.sortingLayerName = "UI";
            blockerCanvas.sortingOrder = 32766;

            Image img = _raycastBlocker.GetComponent<Image>();
            img.color = Color.clear;
            img.raycastTarget = true;

            _raycastBlocker.SetActive(false);
        }

        private void ElevateTriggerAboveBlocker(bool elevate)
        {
            if (elevate)
            {
                if (_triggerCanvas == null)
                {
                    _triggerCanvas = GetComponent<Canvas>();
                    if (_triggerCanvas == null)
                    {
                        _triggerCanvas = gameObject.AddComponent<Canvas>();
                        _addedTriggerCanvas = true;
                    }
                    else
                    {
                        _prevOverrideSorting = _triggerCanvas.overrideSorting;
                        _prevSortingOrder = _triggerCanvas.sortingOrder;
                        _prevSortingLayerName = _triggerCanvas.sortingLayerName;
                    }

                    if (GetComponent<GraphicRaycaster>() == null)
                    {
                        gameObject.AddComponent<GraphicRaycaster>();
                        _addedTriggerRaycaster = true;
                    }
                }

                _triggerCanvas.overrideSorting = true;
                _triggerCanvas.sortingLayerName = "UI";
                _triggerCanvas.sortingOrder = 32767;
            }
            else if (_triggerCanvas != null)
            {
                if (_addedTriggerRaycaster)
                {
                    GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
                    if (raycaster != null) Destroy(raycaster);
                    _addedTriggerRaycaster = false;
                }

                if (_addedTriggerCanvas)
                {
                    Destroy(_triggerCanvas);
                    _triggerCanvas = null;
                    _addedTriggerCanvas = false;
                }
                else
                {
                    _triggerCanvas.overrideSorting = _prevOverrideSorting;
                    _triggerCanvas.sortingLayerName = _prevSortingLayerName;
                    _triggerCanvas.sortingOrder = _prevSortingOrder;
                    _triggerCanvas = null;
                }
            }
        }

        private void SyncImageToggle(bool active)
        {
            if (imageToggle != null)
                imageToggle.SetUsingSecond(active);
        }

        private void OnActiveSceneChanged(Scene prev, Scene next)
        {
            if (_isRevealed && autoCloseOnSceneChange)
                Hide();
        }

        /// <summary>記錄目前所在的大小場景與房間索引，供後續偵測切換。</summary>
        private void RecordCurrentSceneState()
        {
            if (RoomUIManager.Instance != null)
            {
                _hasRecordedRoomUI = true;
                _lastBigSceneIndex = RoomUIManager.Instance.CurrentBigSceneIndex;
                _lastRoomIndex = RoomUIManager.Instance.CurrentRoomIndex;
            }
            else
            {
                _hasRecordedRoomUI = false;
            }

            if (BigSceneManager.Instance != null)
            {
                _hasRecordedBigSceneManager = true;
                _lastBigSceneManagerId = BigSceneManager.Instance.currentSceneId;
                _lastBigSceneManagerRoomIndex = BigSceneManager.Instance.currentRoomIndex;
            }
            else
            {
                _hasRecordedBigSceneManager = false;
            }
        }

        /// <summary>檢查大場景或小場景（房間）是否已切換。</summary>
        private bool HasSceneOrRoomChanged()
        {
            if (RoomUIManager.Instance != null)
            {
                if (!_hasRecordedRoomUI)
                {
                    _hasRecordedRoomUI = true;
                    _lastBigSceneIndex = RoomUIManager.Instance.CurrentBigSceneIndex;
                    _lastRoomIndex = RoomUIManager.Instance.CurrentRoomIndex;
                }
                else if (RoomUIManager.Instance.CurrentBigSceneIndex != _lastBigSceneIndex ||
                         RoomUIManager.Instance.CurrentRoomIndex != _lastRoomIndex)
                {
                    return true;
                }
            }

            if (BigSceneManager.Instance != null)
            {
                if (!_hasRecordedBigSceneManager)
                {
                    _hasRecordedBigSceneManager = true;
                    _lastBigSceneManagerId = BigSceneManager.Instance.currentSceneId;
                    _lastBigSceneManagerRoomIndex = BigSceneManager.Instance.currentRoomIndex;
                }
                else if (BigSceneManager.Instance.currentSceneId != _lastBigSceneManagerId ||
                         BigSceneManager.Instance.currentRoomIndex != _lastBigSceneManagerRoomIndex)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>檢查滑鼠點擊是否命中燈泡以外的 UI 或世界物件。</summary>
        private bool IsClickingOtherObject()
        {
            if (EventSystem.current != null)
            {
                PointerEventData pointerData = new PointerEventData(EventSystem.current)
                {
                    position = Input.mousePosition
                };
                _raycastResults.Clear();
                EventSystem.current.RaycastAll(pointerData, _raycastResults);

                if (_raycastResults.Count > 0)
                {
                    GameObject topHit = _raycastResults[0].gameObject;
                    if (topHit == gameObject || topHit.transform.IsChildOf(transform))
                        return false;

                    return true;
                }
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 mousePos = Input.mousePosition;
                Ray ray = cam.ScreenPointToRay(mousePos);
                if (Physics.Raycast(ray, out RaycastHit hit3D))
                {
                    if (hit3D.transform != transform && !hit3D.transform.IsChildOf(transform))
                        return true;
                }

                Vector2 worldPoint2D = cam.ScreenToWorldPoint(mousePos);
                Collider2D hit2D = Physics2D.OverlapPoint(worldPoint2D);
                if (hit2D != null && hit2D.transform != transform && !hit2D.transform.IsChildOf(transform))
                    return true;
            }

            return false;
        }
    }
}
