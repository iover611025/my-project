using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace X
{
    public class UIPanelManager : MonoBehaviour
    {
        public static UIPanelManager Instance;

        private struct PanelState
        {
            public GameObject panel;
            public PanelActivator settings; // 儲存該層的透明度與距離設定
        }

        private Stack<PanelState> _history = new Stack<PanelState>();

        [Header("共用返回按鈕實體")]
        private GameObject _activeReturnObj;
        private Image _activeReturnImage;
        private Button _activeReturnButton;
        public bool IsBlockingInput;
        private bool _isTransitioning;
        public bool IsTransitioning => _isTransitioning;
        private Image _fadeOverlayImage;

        void Awake() { Instance = this; }

        public void PushPanelWithZoom(GameObject panel, PanelActivator settings)
        {
            if (_isTransitioning || panel == null) return;

            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.ForceCloseDialogue();
            }

            CinemachineCamera cam = null;
            float fromLens = 0f;
            float toLens = 0f;
            bool hasZoom = settings != null &&
                           settings.enableZoomEffect &&
                           Mathf.Abs(settings.lensZoomAmount) > 0.0001f &&
                           settings.TryPrepareZoomIn(out cam, out fromLens, out toLens);
            bool hasFade = settings != null && settings.useBlackFade;

            if (hasZoom || hasFade)
            {
                StartCoroutine(AnimateTransitionCoroutine(hasZoom ? cam : null, fromLens, toLens, settings, () => PushPanel(panel, settings)));
                return;
            }

            PushPanel(panel, settings);
        }

        public void PushPanel(GameObject panel, PanelActivator settings)
        {
            // --- 新增：當放大檢視或開啟子面板時，強制關閉對話框 ---
            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.ForceCloseDialogue();
            }
            // ----------------------------------------------------

            // 如果堆疊中有前一個，先把它「凍結」
            IsBlockingInput = true;
            if (_history.Count > 0)
            {
                var top = _history.Peek();
                if (top.panel.TryGetComponent<CanvasGroup>(out var cg))
                {
                    cg.interactable = false;
                    cg.blocksRaycasts = false;
                }
            }

            panel.SetActive(true);
            _history.Push(new PanelState { panel = panel, settings = settings });

            // 確保返回按鈕存在且在最前層
            SetupReturnButton(settings);
        }

        private void SetupReturnButton(PanelActivator settings)
        {
            // 如果還沒生成過按鈕，則生成
            if (_activeReturnObj == null && settings.returnPrefab != null)
            {
                _activeReturnObj = Instantiate(settings.returnPrefab, settings.returnParentCanvas?.transform ?? transform, false);
                _activeReturnImage = _activeReturnObj.GetComponentInChildren<Image>();
                _activeReturnButton = _activeReturnObj.GetComponentInChildren<Button>();

                if (_activeReturnButton == null) _activeReturnButton = _activeReturnObj.AddComponent<Button>();
                _activeReturnButton.onClick.AddListener(PopPanel);
            }

            if (_activeReturnObj != null)
            {
                _activeReturnObj.SetActive(true);
                _activeReturnObj.transform.SetAsLastSibling();
            }
        }

        public void PopPanel()
        {
            if (_history.Count == 0 || _isTransitioning) return;

            // --- 新增：當玩家點擊返回（Fade按鈕）時，立即關閉對話框 ---
            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.ForceCloseDialogue();
            }
            // -------------------------------------------------------

            var top = _history.Peek();
            if (top.settings != null && top.settings.ShouldTransitionOnReturn)
            {
                CinemachineCamera cam = null;
                float fromLens = 0f;
                float toLens = 0f;
                bool hasZoom = top.settings.enableZoomEffect &&
                               top.settings.TryPrepareZoomOut(out cam, out fromLens, out toLens);
                bool hasFade = top.settings.useBlackFade;

                if (hasZoom || hasFade)
                {
                    StartCoroutine(AnimateTransitionCoroutine(hasZoom ? cam : null, fromLens, toLens, top.settings, CompletePopPanel));
                    return;
                }
            }

            CompletePopPanel();
        }

        private IEnumerator AnimateTransitionCoroutine(
            CinemachineCamera cam,
            float fromLens,
            float toLens,
            PanelActivator settings,
            Action onSwitch)
        {
            _isTransitioning = true;
            IsBlockingInput = true;

            float fadeIn = settings.useBlackFade ? Mathf.Max(0f, settings.fadeInDuration) : 0f;
            float stay = settings.useBlackFade ? Mathf.Max(0f, settings.blackStayDuration) : 0f;
            float fadeOut = settings.useBlackFade ? Mathf.Max(0f, settings.fadeOutDuration) : 0f;
            float fadeTotal = fadeIn + stay + fadeOut;

            float zoomDur = cam != null ? Mathf.Max(0f, settings.zoomDuration) : 0f;
            float totalDuration = Mathf.Max(zoomDur, fadeTotal);
            float fadeStart = (totalDuration - fadeTotal) * 0.5f;
            float switchTime = settings.useBlackFade
                ? fadeStart + fadeIn + stay * 0.5f
                : totalDuration * 0.5f;

            bool switched = false;

            if (totalDuration <= 0f)
            {
                if (cam != null) settings.ApplyLensProgress(cam, fromLens, toLens, 1f);
                onSwitch?.Invoke();
                switched = true;
                SetFadeAlpha(0f);
            }
            else
            {
                float elapsed = 0f;
                while (elapsed < totalDuration)
                {
                    float lensT = Mathf.Clamp01(elapsed / totalDuration);
                    if (cam != null)
                    {
                        settings.ApplyLensProgress(cam, fromLens, toLens, lensT);
                    }

                    if (!switched && elapsed >= switchTime)
                    {
                        switched = true;
                        onSwitch?.Invoke();
                    }

                    if (settings.useBlackFade)
                    {
                        float fadeElapsed = elapsed - fadeStart;
                        float alpha;
                        if (fadeElapsed < 0f)
                        {
                            alpha = 0f;
                        }
                        else if (fadeElapsed < fadeIn)
                        {
                            alpha = fadeIn > 0f ? fadeElapsed / fadeIn : 1f;
                        }
                        else if (fadeElapsed < fadeIn + stay)
                        {
                            alpha = 1f;
                        }
                        else if (fadeElapsed < fadeTotal)
                        {
                            alpha = fadeOut > 0f ? 1f - ((fadeElapsed - fadeIn - stay) / fadeOut) : 0f;
                        }
                        else
                        {
                            alpha = 0f;
                        }
                        SetFadeAlpha(alpha);
                    }

                    yield return null;
                    elapsed += Time.deltaTime;
                }

                if (cam != null)
                {
                    settings.ApplyLensProgress(cam, fromLens, toLens, 1f);
                }
                if (!switched)
                {
                    switched = true;
                    onSwitch?.Invoke();
                }
                SetFadeAlpha(0f);
            }

            _isTransitioning = false;
            IsBlockingInput = _history.Count > 0;
        }

        private void SetFadeAlpha(float alpha)
        {
            float clamped = Mathf.Clamp01(alpha);
            if (_fadeOverlayImage == null)
            {
                if (clamped <= 0.0001f) return;
                CreateFadeOverlay();
            }

            bool shouldShow = clamped > 0.0001f;
            if (_fadeOverlayImage.gameObject.activeSelf != shouldShow)
            {
                _fadeOverlayImage.gameObject.SetActive(shouldShow);
            }

            if (shouldShow)
            {
                _fadeOverlayImage.color = new Color(0f, 0f, 0f, clamped);
            }
        }

        private void CreateFadeOverlay()
        {
            var canvasGO = new GameObject("[UIPanelManager] BlackFadeOverlay");
            canvasGO.transform.SetParent(transform, false);

            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;
            canvasGO.AddComponent<CanvasScaler>();

            var imageGO = new GameObject("FadeImage");
            imageGO.transform.SetParent(canvasGO.transform, false);

            _fadeOverlayImage = imageGO.AddComponent<Image>();
            _fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
            _fadeOverlayImage.raycastTarget = false;

            var rt = imageGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            imageGO.SetActive(false);
        }

        private void CompletePopPanel()
        {
            if (_history.Count == 0) return;

            var last = _history.Pop();
            last.panel.SetActive(false);

            // ... (其餘原有的 PopPanel 邏輯，包含恢復攝影機晃動等)
            if (_history.Count > 0)
            {
                // ...
            }
            else
            {
                if (CameraFollowMouse.Instance != null) CameraFollowMouse.Instance.SetSwayPaused(false);
                if (_activeReturnObj != null) _activeReturnObj.SetActive(false);
                IsBlockingInput = false;
            }
        }

        /// <summary>
        /// 供外部腳本呼叫：強制關閉所有已開啟的面板並清理 Return 按鈕。
        /// 用於面板被外部邏輯（如解謎成功、條件達成等）直接關閉時，
        /// 確保 UIPanelManager 的堆疊與 UI 狀態保持同步。
        /// </summary>
        public void ForceCloseAllPanels()
        {
            StopAllCoroutines();
            _isTransitioning = false;
            SetFadeAlpha(0f);

            // 關閉對話框
            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.ForceCloseDialogue();
            }

            PanelActivator bottomZoomSettings = null;

            // 逐一關閉堆疊中所有面板
            while (_history.Count > 0)
            {
                var state = _history.Pop();
                if (state.settings != null && state.settings.ShouldTransitionOnReturn)
                {
                    bottomZoomSettings = state.settings;
                }
                if (state.panel != null)
                {
                    state.panel.SetActive(false);
                }
            }

            // 立即還原最底層的 Lens 設定
            if (bottomZoomSettings != null)
            {
                bottomZoomSettings.ResetLensImmediate();
            }

            // 隱藏 Return 按鈕
            if (_activeReturnObj != null)
            {
                _activeReturnObj.SetActive(false);
            }

            // 解除面板暫停攝影機晃動（保留玩家原本的設定）
            if (CameraFollowMouse.Instance != null)
            {
                CameraFollowMouse.Instance.SetSwayPaused(false);
            }

            // 解除輸入阻擋
            IsBlockingInput = false;
        }

        /// <summary>
        /// 替換堆疊頂層的面板（不改變堆疊深度）。
        /// 適用於：放大畫面中透過道具互動切換物件狀態時
        /// （例如：花盆「初始」→「種子」），讓 Return 按鈕指向新面板，
        /// 玩家點擊 Return 能正確關閉新面板並返回房間。
        /// </summary>
        public void ReplaceTopPanel(GameObject newPanel)
        {
            if (_history.Count == 0 || newPanel == null) return;

            // 取出舊的頂層（面板已經被外部關閉了，只需更新堆疊記錄）
            var oldState = _history.Pop();

            // 確保舊面板已關閉
            if (oldState.panel != null && oldState.panel.activeSelf)
            {
                oldState.panel.SetActive(false);
            }

            // 開啟新面板並推入堆疊（沿用原本的 settings，保留 return 設定）
            newPanel.SetActive(true);
            _history.Push(new PanelState { panel = newPanel, settings = oldState.settings });

            // 確保 Return 按鈕維持在最前層
            if (_activeReturnObj != null)
            {
                _activeReturnObj.transform.SetAsLastSibling();
            }
        }

        void Update()
        {
            // 處理當前最上層的透明度邏輯 (鏽湖風格)
            if (_history.Count > 0 && _activeReturnImage != null)
            {
                var current = _history.Peek().settings;
                UpdateAlpha(current);
            }
        }

        private void UpdateAlpha(PanelActivator s)
        {
            Vector2 screenCenter = RectTransformUtility.WorldToScreenPoint(_activeReturnImage.canvas?.worldCamera, _activeReturnImage.rectTransform.position);
            float distY = Mathf.Abs(Input.mousePosition.y - screenCenter.y);
            float t = Mathf.Clamp01(1f - (distY / Mathf.Max(0.0001f, s.revealRadius)));
            float alpha = Mathf.Lerp(s.minAlpha, s.maxAlpha, s.proximityCurve.Evaluate(t));

            Color c = _activeReturnImage.color;
            c.a = alpha;
            _activeReturnImage.color = c;
        }
    }
}