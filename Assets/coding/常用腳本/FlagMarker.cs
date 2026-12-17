using UnityEngine;
using UnityEngine.UI;

namespace X
{
    /// <summary>
    /// 掛在「可被標記旗幟」的物件上。
    /// 旗幟可透過呼叫 AddFlag() / RemoveFlag() / ToggleFlag() 增刪。
    /// 由 FlagRevealTrigger（燈泡）統一控制顯示，
    /// 只有在燈泡開啟 且 此物件有旗幟（hasFlag == true）時才會顯示此物件。
    ///
    /// 使用方式：
    ///   1. 將此腳本掛在目標物件上。
    ///   2. 在任意 OnClick() 或 UnityEvent 呼叫 AddFlag() / RemoveFlag() / ToggleFlag()。
    ///   3. 顯示狀態由 FlagRevealTrigger 統一控制。
    /// </summary>
    public class FlagMarker : MonoBehaviour
    {
        [Header("旗幟設定")]
        [Tooltip("物件的初始旗幟狀態。")]
        [SerializeField] private bool hasFlag = false;

        private bool _revealActive = false;
        private Canvas _markerCanvas;
        private bool _addedMarkerCanvas;
        private bool _prevOverrideSorting;
        private int _prevSortingOrder;
        private string _prevSortingLayerName;

        // ────────────────────────────────────────────────────────────
        // 公開方法：供 OnClick() / UnityEvent 呼叫，管理旗幟狀態
        // ────────────────────────────────────────────────────────────

        /// <summary>增加旗幟。若燈泡已開啟，立即顯示此物件。</summary>
        public void AddFlag()
        {
            hasFlag = true;
            RefreshVisibility();
        }

        /// <summary>移除旗幟，並立即隱藏此物件。</summary>
        public void RemoveFlag()
        {
            hasFlag = false;
            RefreshVisibility();
        }

        /// <summary>切換旗幟狀態（有則移除，無則增加）。</summary>
        public void ToggleFlag()
        {
            hasFlag = !hasFlag;
            RefreshVisibility();
        }

        /// <summary>查詢目前是否有旗幟。</summary>
        public bool HasFlag => hasFlag;

        // ────────────────────────────────────────────────────────────
        // 由 FlagRevealTrigger（燈泡）呼叫
        // ────────────────────────────────────────────────────────────

        /// <summary>
        /// 由燈泡呼叫，設定目前是否為「顯示模式」。
        /// 只有在顯示模式 且 有旗幟時才會顯示此物件。
        /// </summary>
        public void SetRevealActive(bool active)
        {
            _revealActive = active;
            RefreshVisibility();
        }

        // ────────────────────────────────────────────────────────────
        // 內部方法
        // ────────────────────────────────────────────────────────────

        /// <summary>根據燈泡狀態與旗幟狀態決定物件是否顯示。</summary>
        private void RefreshVisibility()
        {
            bool visible = _revealActive && hasFlag;
            ElevateAboveCloseup(visible);
            gameObject.SetActive(visible);
        }

        private void ElevateAboveCloseup(bool elevate)
        {
            if (elevate)
            {
                if (_markerCanvas == null)
                {
                    _markerCanvas = GetComponent<Canvas>();
                    if (_markerCanvas == null)
                    {
                        _markerCanvas = gameObject.AddComponent<Canvas>();
                        _addedMarkerCanvas = true;
                    }
                    else
                    {
                        _prevOverrideSorting = _markerCanvas.overrideSorting;
                        _prevSortingOrder = _markerCanvas.sortingOrder;
                        _prevSortingLayerName = _markerCanvas.sortingLayerName;
                    }
                }

                _markerCanvas.overrideSorting = true;
                _markerCanvas.sortingLayerName = "UI";
                _markerCanvas.sortingOrder = 32765;
            }
            else if (_markerCanvas != null)
            {
                if (_addedMarkerCanvas)
                {
                    Destroy(_markerCanvas);
                    _markerCanvas = null;
                    _addedMarkerCanvas = false;
                }
                else
                {
                    _markerCanvas.overrideSorting = _prevOverrideSorting;
                    _markerCanvas.sortingLayerName = _prevSortingLayerName;
                    _markerCanvas.sortingOrder = _prevSortingOrder;
                    _markerCanvas = null;
                }
            }
        }
    }
}
