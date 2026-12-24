using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace X
{
    /// <summary>
    /// 點擊時把目標 Image 換成 inspector 指定的另一張 sprite（可單向或可切換回原始 sprite）。
    /// 若未在 Inspector 指定 targetImage，會嘗試使用此 GameObject 上的 Image 元件。
    /// </summary>
    public class ImageToggleOnClick : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("要切換的目標 Image（若留空，會自動取得此 GameObject 的 Image）")]
        public Image targetImage;

        [Tooltip("點擊後要套用的第二張圖（拖入）")]
        public Sprite sprite2;

        [Tooltip("顯示第二張圖時的透明度（0 = 全透明，1 = 不透明）")]
        [Range(0f, 1f)]
        public float sprite2Alpha = 1f;

        [Tooltip("是否允許再次點擊切回原始圖（toggle 行為）。若 false，點擊後僅替換一次。")]
        public bool toggleBack = false;

        private Sprite _originalSprite;
        private float _originalAlpha = 1f;
        private bool _isUsingSecond = false;

        void Awake()
        {
            if (targetImage == null)
                targetImage = GetComponent<Image>();

            if (targetImage != null)
            {
                _originalSprite = targetImage.sprite;
                _originalAlpha = targetImage.color.a;
            }
        }

        /// <summary>目前是否正在顯示第二張圖。</summary>
        public bool IsUsingSecond => _isUsingSecond;

        /// <summary>直接設定是否顯示第二張圖（供外部腳本同步狀態使用）。</summary>
        public void SetUsingSecond(bool useSecond)
        {
            if (targetImage == null || sprite2 == null) return;

            _isUsingSecond = useSecond;
            targetImage.sprite = useSecond ? sprite2 : _originalSprite;

            Color color = targetImage.color;
            color.a = useSecond ? sprite2Alpha : _originalAlpha;
            targetImage.color = color;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (targetImage == null || sprite2 == null) return;

            if (toggleBack)
            {
                // 切換回/去第二張圖
                SetUsingSecond(!_isUsingSecond);
            }
            else
            {
                // 單向替換：若已是第二張則不做事
                if (!_isUsingSecond)
                {
                    SetUsingSecond(true);
                }
            }
        }
    }
}