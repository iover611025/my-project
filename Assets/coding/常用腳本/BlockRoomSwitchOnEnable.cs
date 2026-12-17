using UnityEngine;

namespace X
{
    /// <summary>
    /// 掛載於 UI 物件或面板上，當物件開啟時透過 UIPanelManager.IsBlockingInput 阻擋玩家切換房間畫面。
    /// 支援多個物件同時開啟時的計數保護，避免其中一個關閉時誤解除其他物件的阻擋狀態。
    /// </summary>
    public class BlockRoomSwitchOnEnable : MonoBehaviour
    {
        private static int _activeBlockCount;
        private bool _isBlocking;

        private void OnEnable()
        {
            if (_isBlocking) return;

            _isBlocking = true;
            _activeBlockCount++;

            if (UIPanelManager.Instance != null)
            {
                UIPanelManager.Instance.IsBlockingInput = true;
            }
        }

        private void OnDisable()
        {
            if (!_isBlocking) return;

            _isBlocking = false;
            _activeBlockCount = Mathf.Max(0, _activeBlockCount - 1);

            if (_activeBlockCount == 0 && UIPanelManager.Instance != null)
            {
                UIPanelManager.Instance.IsBlockingInput = false;
            }
        }
    }
}
