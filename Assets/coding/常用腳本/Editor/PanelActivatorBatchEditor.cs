using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

namespace X
{
    public class PanelActivatorBatchEditor : EditorWindow
    {
        private enum TargetScope
        {
            AllInScene,
            SelectedOnly
        }

        private TargetScope _scope = TargetScope.AllInScene;
        private Vector2 _scrollPos;
        private bool _showTargetList = true;

        private readonly List<PanelActivator> _targets = new List<PanelActivator>();
        private readonly Dictionary<PanelActivator, bool> _includeMap = new Dictionary<PanelActivator, bool>();

        // 攝影機控制
        private bool _applyDisableSway;
        private bool _disableSwayOnOpen = true;

        // Lens 縮放特效設定
        private bool _applyTargetCamera;
        private CinemachineCamera _targetCamera;

        private bool _applyEnableZoomEffect;
        private bool _enableZoomEffect = true;

        private bool _applyLensZoomAmount;
        private float _lensZoomAmount = 2f;

        private bool _applyZoomDuration;
        private float _zoomDuration = 0.3f;

        private bool _applySwitchProgress;
        private float _switchProgress = 0.5f;

        private bool _applyZoomCurve;
        private AnimationCurve _zoomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        // 鏽湖式透明度設定
        private bool _applyRevealRadius;
        private float _revealRadius = 200f;

        private bool _applyMinAlpha;
        private float _minAlpha = 0f;

        private bool _applyMaxAlpha;
        private float _maxAlpha = 1f;

        private bool _applyProximityCurve;
        private AnimationCurve _proximityCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        // Return 設定
        private bool _applyReturnPrefab;
        private GameObject _returnPrefab;

        private bool _applyReturnParentCanvas;
        private Canvas _returnParentCanvas;

        [MenuItem("Tools/PanelActivator 批次調整工具")]
        public static void ShowWindow()
        {
            var window = GetWindow<PanelActivatorBatchEditor>("PanelActivator 批次調整");
            window.minSize = new Vector2(400f, 520f);
            window.RefreshTargets();
        }

        private void OnEnable()
        {
            RefreshTargets();
        }

        private void OnSelectionChange()
        {
            if (_scope == TargetScope.SelectedOnly)
            {
                RefreshTargets();
                Repaint();
            }
        }

        private void OnGUI()
        {
            DrawHeaderSection();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawTargetListSection();
            EditorGUILayout.Space(6f);

            DrawCameraSection();
            DrawLensZoomSection();
            DrawAlphaSection();
            DrawReturnSection();

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6f);
            DrawFooterButtons();
        }

        private void DrawHeaderSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("目標範圍設定", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            _scope = (TargetScope)EditorGUILayout.EnumPopup("套用範圍", _scope);
            if (EditorGUI.EndChangeCheck())
            {
                RefreshTargets();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("重新掃描場景物件"))
            {
                RefreshTargets();
            }

            if (GUILayout.Button("從選取物件讀取範本"))
            {
                LoadFromSelected();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawTargetListSection()
        {
            int activeCount = GetIncludedTargets().Count;
            _showTargetList = EditorGUILayout.Foldout(_showTargetList, $"目標物件清單 ({activeCount} / {_targets.Count})", true);
            if (!_showTargetList) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (_targets.Count == 0)
            {
                EditorGUILayout.LabelField("找不到符合條件的 PanelActivator。", EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("全選", EditorStyles.miniButtonLeft))
                {
                    SetAllIncluded(true);
                }
                if (GUILayout.Button("全不選", EditorStyles.miniButtonRight))
                {
                    SetAllIncluded(false);
                }
                EditorGUILayout.EndHorizontal();

                foreach (PanelActivator target in _targets)
                {
                    if (target == null) continue;

                    EditorGUILayout.BeginHorizontal();
                    bool included = _includeMap.TryGetValue(target, out bool val) && val;
                    bool newIncluded = EditorGUILayout.Toggle(included, GUILayout.Width(18f));
                    if (newIncluded != included)
                    {
                        _includeMap[target] = newIncluded;
                    }

                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.ObjectField(target, typeof(PanelActivator), true);
                    }

                    if (GUILayout.Button("選取", EditorStyles.miniButton, GUILayout.Width(45f)))
                    {
                        Selection.activeGameObject = target.gameObject;
                        EditorGUIUtility.PingObject(target.gameObject);
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawCameraSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("攝影機控制", EditorStyles.boldLabel);
            DrawToggleField(ref _applyDisableSway, "Disable Sway On Open", () =>
            {
                _disableSwayOnOpen = EditorGUILayout.Toggle(_disableSwayOnOpen);
            });
            EditorGUILayout.EndVertical();
        }

        private void DrawLensZoomSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Lens 縮放特效設定", EditorStyles.boldLabel);

            DrawToggleField(ref _applyTargetCamera, "Target Camera", () =>
            {
                _targetCamera = (CinemachineCamera)EditorGUILayout.ObjectField(_targetCamera, typeof(CinemachineCamera), true);
            });

            DrawToggleField(ref _applyEnableZoomEffect, "Enable Zoom Effect", () =>
            {
                _enableZoomEffect = EditorGUILayout.Toggle(_enableZoomEffect);
            });

            DrawToggleField(ref _applyLensZoomAmount, "Lens Zoom Amount", () =>
            {
                _lensZoomAmount = EditorGUILayout.FloatField(_lensZoomAmount);
            });

            DrawToggleField(ref _applyZoomDuration, "Zoom Duration", () =>
            {
                _zoomDuration = Mathf.Max(0f, EditorGUILayout.FloatField(_zoomDuration));
            });

            DrawToggleField(ref _applySwitchProgress, "Switch Progress", () =>
            {
                _switchProgress = EditorGUILayout.Slider(_switchProgress, 0f, 1f);
            });

            DrawToggleField(ref _applyZoomCurve, "Zoom Curve", () =>
            {
                _zoomCurve = EditorGUILayout.CurveField(_zoomCurve ?? AnimationCurve.EaseInOut(0f, 0f, 1f, 1f));
            });

            EditorGUILayout.EndVertical();
        }

        private void DrawAlphaSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("鏽湖式透明度設定", EditorStyles.boldLabel);

            DrawToggleField(ref _applyRevealRadius, "Reveal Radius", () =>
            {
                _revealRadius = Mathf.Max(0f, EditorGUILayout.FloatField(_revealRadius));
            });

            DrawToggleField(ref _applyMinAlpha, "Min Alpha", () =>
            {
                _minAlpha = EditorGUILayout.Slider(_minAlpha, 0f, 1f);
            });

            DrawToggleField(ref _applyMaxAlpha, "Max Alpha", () =>
            {
                _maxAlpha = EditorGUILayout.Slider(_maxAlpha, 0f, 1f);
            });

            DrawToggleField(ref _applyProximityCurve, "Proximity Curve", () =>
            {
                _proximityCurve = EditorGUILayout.CurveField(_proximityCurve ?? AnimationCurve.EaseInOut(0f, 0f, 1f, 1f));
            });

            EditorGUILayout.EndVertical();
        }

        private void DrawReturnSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Return 設定", EditorStyles.boldLabel);

            DrawToggleField(ref _applyReturnPrefab, "Return Prefab", () =>
            {
                _returnPrefab = (GameObject)EditorGUILayout.ObjectField(_returnPrefab, typeof(GameObject), false);
            });

            DrawToggleField(ref _applyReturnParentCanvas, "Return Parent Canvas", () =>
            {
                _returnParentCanvas = (Canvas)EditorGUILayout.ObjectField(_returnParentCanvas, typeof(Canvas), true);
            });

            EditorGUILayout.EndVertical();
        }

        private void DrawToggleField(ref bool applyFlag, string label, System.Action drawField)
        {
            EditorGUILayout.BeginHorizontal();
            applyFlag = EditorGUILayout.Toggle(applyFlag, GUILayout.Width(18f));
            EditorGUILayout.LabelField(label, GUILayout.Width(145f));
            using (new EditorGUI.DisabledScope(!applyFlag))
            {
                drawField();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawFooterButtons()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("全部勾選套用"))
            {
                SetAllApplyFlags(true);
            }
            if (GUILayout.Button("全部取消勾選"))
            {
                SetAllApplyFlags(false);
            }
            EditorGUILayout.EndHorizontal();

            GUI.backgroundColor = new Color(0.35f, 0.8f, 0.45f);
            if (GUILayout.Button("套用到目標物件", GUILayout.Height(32f)))
            {
                ApplyToTargets();
            }
            GUI.backgroundColor = Color.white;
        }

        private void RefreshTargets()
        {
            _targets.Clear();

            if (_scope == TargetScope.AllInScene)
            {
                var found = FindObjectsByType<PanelActivator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                _targets.AddRange(found);
            }
            else
            {
                foreach (GameObject go in Selection.gameObjects)
                {
                    if (go == null) continue;
                    var activator = go.GetComponent<PanelActivator>();
                    if (activator != null && !_targets.Contains(activator))
                    {
                        _targets.Add(activator);
                    }
                }
            }

            var nextMap = new Dictionary<PanelActivator, bool>();
            foreach (PanelActivator target in _targets)
            {
                bool keep = _includeMap.TryGetValue(target, out bool prev) ? prev : true;
                nextMap[target] = keep;
            }
            _includeMap.Clear();
            foreach (var kv in nextMap)
            {
                _includeMap[kv.Key] = kv.Value;
            }
        }

        private void SetAllIncluded(bool included)
        {
            foreach (PanelActivator target in _targets)
            {
                if (target != null)
                {
                    _includeMap[target] = included;
                }
            }
        }

        private void SetAllApplyFlags(bool value)
        {
            _applyDisableSway = value;
            _applyTargetCamera = value;
            _applyEnableZoomEffect = value;
            _applyLensZoomAmount = value;
            _applyZoomDuration = value;
            _applySwitchProgress = value;
            _applyZoomCurve = value;
            _applyRevealRadius = value;
            _applyMinAlpha = value;
            _applyMaxAlpha = value;
            _applyProximityCurve = value;
            _applyReturnPrefab = value;
            _applyReturnParentCanvas = value;
        }

        private List<PanelActivator> GetIncludedTargets()
        {
            var list = new List<PanelActivator>();
            foreach (PanelActivator target in _targets)
            {
                if (target != null && _includeMap.TryGetValue(target, out bool included) && included)
                {
                    list.Add(target);
                }
            }
            return list;
        }

        private void LoadFromSelected()
        {
            PanelActivator source = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<PanelActivator>()
                : null;

            if (source == null)
            {
                EditorUtility.DisplayDialog("提示", "請先在場景中選取一個掛有 PanelActivator 的物件。", "確定");
                return;
            }

            _disableSwayOnOpen = source.disableSwayOnOpen;
            _targetCamera = source.targetCamera;
            _enableZoomEffect = source.enableZoomEffect;
            _lensZoomAmount = source.lensZoomAmount;
            _zoomDuration = source.zoomDuration;
            _zoomCurve = CloneCurve(source.zoomCurve);
            _revealRadius = source.revealRadius;
            _minAlpha = source.minAlpha;
            _maxAlpha = source.maxAlpha;
            _proximityCurve = CloneCurve(source.proximityCurve);
            _returnPrefab = source.returnPrefab;
            _returnParentCanvas = source.returnParentCanvas;

            Repaint();
        }

        private void ApplyToTargets()
        {
            List<PanelActivator> targets = GetIncludedTargets();
            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("提示", "沒有可套用的目標物件。", "確定");
                return;
            }

            Undo.RecordObjects(targets.ToArray(), "Batch Update PanelActivator");

            foreach (PanelActivator target in targets)
            {
                if (_applyDisableSway) target.disableSwayOnOpen = _disableSwayOnOpen;
                if (_applyTargetCamera) target.targetCamera = _targetCamera;
                if (_applyEnableZoomEffect) target.enableZoomEffect = _enableZoomEffect;
                if (_applyLensZoomAmount) target.lensZoomAmount = _lensZoomAmount;
                if (_applyZoomDuration) target.zoomDuration = _zoomDuration;
                if (_applyZoomCurve) target.zoomCurve = CloneCurve(_zoomCurve);
                if (_applyRevealRadius) target.revealRadius = _revealRadius;
                if (_applyMinAlpha) target.minAlpha = _minAlpha;
                if (_applyMaxAlpha) target.maxAlpha = _maxAlpha;
                if (_applyProximityCurve) target.proximityCurve = CloneCurve(_proximityCurve);
                if (_applyReturnPrefab) target.returnPrefab = _returnPrefab;
                if (_applyReturnParentCanvas) target.returnParentCanvas = _returnParentCanvas;

                EditorUtility.SetDirty(target);
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }

            Debug.Log($"[PanelActivatorBatchEditor] 已批次更新 {targets.Count} 個 PanelActivator 物件。");
        }

        private static AnimationCurve CloneCurve(AnimationCurve source)
        {
            if (source == null)
            {
                return AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            }
            return new AnimationCurve(source.keys)
            {
                preWrapMode = source.preWrapMode,
                postWrapMode = source.postWrapMode
            };
        }
    }
}
