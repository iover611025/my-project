using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;

namespace X
{

    public class PanelActivator : MonoBehaviour, IPointerClickHandler
    {
        [Header("Panel 設定")]
        public GameObject panelToOpen;

        // 新增：設定開啟此面板時，是否要關閉攝影機晃動
        [Header("攝影機控制")]
        public bool disableSwayOnOpen = true;

        [Header("Lens 縮放特效設定")]
        [Tooltip("目標 CinemachineCamera（若留空會自動在場景中尋找）")]
        public CinemachineCamera targetCamera;
        [Tooltip("是否啟用點擊時調高 Lens、返回時調低 Lens 的縮放特效")]
        public bool enableZoomEffect = true;
        [Tooltip("Lens 調整幅度（點擊時加上此數值，返回時減回此數值）")]
        public float lensZoomAmount = 2f;
        [Tooltip("Lens 縮放動畫持續時間（秒，若小於黑幕總時長會自動延長以涵蓋黑幕）")]
        public float zoomDuration = 0.6f;
        [Tooltip("Lens 縮放動畫曲線")]
        public AnimationCurve zoomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("黑幕轉場設定")]
        [Tooltip("是否在切換過程中啟用黑幕轉場效果")]
        public bool useBlackFade = true;
        [Tooltip("黑幕淡入時間（透明 → 全黑），單位：秒")]
        public float fadeInDuration = 0.15f;
        [Tooltip("全黑停留時間（切換面板發生在這段期間的中點），單位：秒")]
        public float blackStayDuration = 0.05f;
        [Tooltip("黑幕淡出時間（全黑 → 透明），單位：秒")]
        public float fadeOutDuration = 0.15f;

        [Header("Return 設定 (由 Manager 統一生成)")]
        public GameObject returnPrefab;
        public Canvas returnParentCanvas;

        [Header("鏽湖式透明度設定")]
        public float revealRadius = 200f;
        [Range(0f, 1f)] public float minAlpha = 0f;
        [Range(0f, 1f)] public float maxAlpha = 1f;
        public AnimationCurve proximityCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private bool _hasZoomed;
        private float _lensBeforeOpen;

        public bool ShouldTransitionOnReturn => (_hasZoomed && enableZoomEffect && ResolveCamera() != null) || useBlackFade;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (panelToOpen == null) return;
            if (UIPanelManager.Instance != null && UIPanelManager.Instance.IsTransitioning) return;

            // 暫停晃動（不覆蓋玩家的設定開關）
            if (disableSwayOnOpen && CameraFollowMouse.Instance != null)
            {
                CameraFollowMouse.Instance.SetSwayPaused(true);
            }

            bool canZoom = enableZoomEffect && Mathf.Abs(lensZoomAmount) > 0.0001f && ResolveCamera() != null;
            if ((canZoom || useBlackFade) && UIPanelManager.Instance != null)
            {
                UIPanelManager.Instance.PushPanelWithZoom(panelToOpen, this);
            }
            else
            {
                _hasZoomed = false;
                UIPanelManager.Instance?.PushPanel(panelToOpen, this);
            }
        }

        /// <summary>
        /// 準備開啟面板時的 Lens 放大參數。
        /// </summary>
        public bool TryPrepareZoomIn(out CinemachineCamera cam, out float fromLens, out float toLens)
        {
            cam = ResolveCamera();
            if (cam == null)
            {
                fromLens = 0f;
                toLens = 0f;
                _hasZoomed = false;
                return false;
            }

            fromLens = GetLensValue(cam);
            _lensBeforeOpen = fromLens;
            _hasZoomed = true;
            toLens = fromLens + lensZoomAmount;
            return true;
        }

        /// <summary>
        /// 準備返回時的 Lens 縮小參數。
        /// </summary>
        public bool TryPrepareZoomOut(out CinemachineCamera cam, out float fromLens, out float toLens)
        {
            if (!_hasZoomed)
            {
                cam = null;
                fromLens = 0f;
                toLens = 0f;
                return false;
            }

            cam = ResolveCamera();
            if (cam == null)
            {
                fromLens = 0f;
                toLens = 0f;
                _hasZoomed = false;
                return false;
            }

            fromLens = GetLensValue(cam);
            toLens = _lensBeforeOpen;
            _hasZoomed = false;
            return true;
        }

        /// <summary>
        /// 依進度套用 Lens 數值。
        /// </summary>
        public void ApplyLensProgress(CinemachineCamera cam, float fromValue, float toValue, float normalizedTime)
        {
            if (cam == null) return;
            float t = Mathf.Clamp01(normalizedTime);
            float curvedT = zoomCurve != null ? zoomCurve.Evaluate(t) : t;
            SetLensValue(cam, Mathf.LerpUnclamped(fromValue, toValue, curvedT));
        }

        /// <summary>
        /// 強制關閉所有面板時立即還原 Lens。
        /// </summary>
        public void ResetLensImmediate()
        {
            if (!_hasZoomed) return;

            CinemachineCamera cam = ResolveCamera();
            if (cam != null)
            {
                SetLensValue(cam, _lensBeforeOpen);
            }

            _hasZoomed = false;
        }

        private CinemachineCamera ResolveCamera()
        {
            if (targetCamera == null)
            {
                targetCamera = FindFirstObjectByType<CinemachineCamera>();
            }
            return targetCamera;
        }

        private static float GetLensValue(CinemachineCamera cam)
        {
            return cam.Lens.Orthographic ? cam.Lens.OrthographicSize : cam.Lens.FieldOfView;
        }

        private static void SetLensValue(CinemachineCamera cam, float value)
        {
            var lens = cam.Lens;
            if (lens.Orthographic)
            {
                lens.OrthographicSize = Mathf.Max(0.01f, value);
            }
            else
            {
                lens.FieldOfView = Mathf.Clamp(value, 1f, 179f);
            }
            cam.Lens = lens;
        }
    }
}