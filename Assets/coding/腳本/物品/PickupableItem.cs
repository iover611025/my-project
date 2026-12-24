using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using System.Collections;
using System.Collections.Generic;

namespace X
{
    public class PickupableItem : MonoBehaviour, IPointerClickHandler
    {
        // 定義拾取模式
        public enum PickupRequirement
        {
            Default,    // 預設：若有空位就進背包，沒空位就拿在手上
            MustBeEmpty // 必須空手：玩家手上不能握有任何東西才能拾取
        }

        /// <summary>
        /// 單筆拾取項目：指定物品 ID 與數量。
        /// 同一個 PickupableItem 可設定多筆不同種類的物品。
        /// </summary>
        [System.Serializable]
        public class PickupEntry
        {
            public int itemID;
            [Min(1), Tooltip("拾取此種物品的數量，最少為 1")]
            public int amount = 1;
        }

        [Header("基礎設定")]
        public ItemDatabase itemDatabase;
        public PickupRequirement pickupRequirement = PickupRequirement.Default;

        [Header("拾取物品清單（可新增多種不同物品）")]
        public List<PickupEntry> pickupItems = new List<PickupEntry>();

        [Header("拾取後事件（可選）")]
        [Tooltip("成功拾取後觸發，可在 Inspector 接任意 function（例如 GameStateManager.AddState）。")]
        public UnityEvent onPickedUp;

        [Header("對話框設定")]
        [Tooltip("勾選後，點擊拾取時同物件上的 UIDialogueTrigger 將不會觸發。\n注意：此元件必須排在 UIDialogueTrigger 之前（Inspector 上方）才有效。")]
        public bool suppressDialogueOnPickup = false;

        [Header("拾取動畫設定（UI 物件）")]
        [Tooltip("勾選後，拾取時會先播放移動與淡出動畫，結束後再跳出提示面板；取消勾選則直接跳出提示。")]
        public bool playPickupAnimation = true;
        [Tooltip("拾取時的相對位移（UI anchoredPosition 偏移量）")]
        public Vector2 moveOffset = new Vector2(0f, 60f);
        [Min(0f), Tooltip("位移動畫持續時間（秒）")]
        public float moveDuration = 0.25f;
        [Min(0f), Tooltip("開始變透明前的延遲時間（秒）；設為與 moveDuration 相同即為先移動再透明")]
        public float fadeDelay = 0.25f;
        [Min(0f), Tooltip("淡出變透明持續時間（秒）")]
        public float fadeDuration = 0.25f;
        [Range(0f, 1f), Tooltip("淡出後的目標透明度")]
        public float targetAlpha = 0f;

        private bool isPickingUp = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            TriggerPickup();
        }

        /// <summary>
        /// 外部呼叫入口（可接在 Button.onClick、對話事件或其他腳本中觸發拾取）
        /// </summary>
        public void TriggerPickup()
        {
            if (isPickingUp) return;

            // 若啟用壓制，在拾取處理前先通知同物件的 UIDialogueTrigger 跳過這次點擊
            if (suppressDialogueOnPickup)
            {
                var trigger = GetComponent<UIDialogueTrigger>();
                if (trigger != null) trigger.SuppressNextClick();
            }
            bool hasConfiguredItems = pickupItems != null && pickupItems.Count > 0;
            if (hasConfiguredItems && itemDatabase == null)
            {
                Debug.LogWarning("[Pickup] 請先將 ItemDatabase 拖進 PickupableItem 腳本的 itemDatabase 欄位！");
                return;
            }

            var inventoryUI = Object.FindFirstObjectByType<InventoryUI>();
            if (hasConfiguredItems && inventoryUI == null) return;

            // --- 檢查「必須空手」的邏輯（即使未設定道具也依舊檢查） ---
            if (pickupRequirement == PickupRequirement.MustBeEmpty)
            {
                if (inventoryUI != null && !inventoryUI.IsHeldEmpty())
                {
                    Debug.Log($"[Pickup] {gameObject.name} 太重或太特殊，你必須先放下手上的東西才能撿起它。");
                    return;
                }
            }

            // --- Default: auto-move item into first empty inventory slot even when holding ---

            ExecutePickup(inventoryUI, hasConfiguredItems);
        }

        private void ExecutePickup(InventoryUI inventoryUI, bool hasConfiguredItems)
        {
            var validEntries = new List<(ItemData data, int qty)>();

            if (hasConfiguredItems)
            {
                // 1. 收集所有有效的拾取資料
                foreach (var entry in pickupItems)
                {
                    if (entry == null) continue;
                    var data = itemDatabase.items.Find(x => x.id == entry.itemID);
                    if (data == null)
                    {
                        Debug.LogWarning($"[Pickup] 找不到 itemID={entry.itemID} 的資料，跳過此筆。");
                        continue;
                    }
                    validEntries.Add((data, Mathf.Max(1, entry.amount)));
                }

                if (validEntries.Count == 0) return;

                // 2. Check space: when holding an item, only slot spaces count (held slot unavailable)
                bool spaceOk = inventoryUI.IsHeldEmpty()
                    ? inventoryUI.HasEnoughSpace(validEntries.Count)
                    : inventoryUI.HasEnoughSlotSpace(validEntries.Count);
                if (!spaceOk)
                {
                    Debug.Log("[Pickup] 物品欄空位不足，無法拾取所有物品。");
                    return;
                }
            }

            // 3. 鎖定狀態；依設定決定先播放動畫或直接完成拾取
            isPickingUp = true;
            if (playPickupAnimation)
                StartCoroutine(PickupSequence(inventoryUI, validEntries));
            else
                CompletePickup(inventoryUI, validEntries);
        }

        private IEnumerator PickupSequence(InventoryUI inventoryUI, List<(ItemData data, int qty)> validEntries)
        {
            var rectTransform = GetComponent<RectTransform>();
            var canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();

            // 動畫期間關閉射線阻擋，避免重複點擊
            canvasGroup.blocksRaycasts = false;

            Vector2 startAnchoredPos = rectTransform != null ? rectTransform.anchoredPosition : (Vector2)transform.localPosition;
            Vector2 endAnchoredPos = startAnchoredPos + moveOffset;
            float startAlpha = canvasGroup.alpha;

            float totalDuration = Mathf.Max(moveDuration, fadeDelay + fadeDuration);
            float elapsed = 0f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;

                // 位移進度
                if (moveDuration > 0f)
                {
                    float moveT = Mathf.Clamp01(elapsed / moveDuration);
                    float smoothMoveT = Mathf.SmoothStep(0f, 1f, moveT);
                    Vector2 currentPos = Vector2.Lerp(startAnchoredPos, endAnchoredPos, smoothMoveT);
                    if (rectTransform != null)
                        rectTransform.anchoredPosition = currentPos;
                    else
                        transform.localPosition = currentPos;
                }
                else
                {
                    if (rectTransform != null)
                        rectTransform.anchoredPosition = endAnchoredPos;
                    else
                        transform.localPosition = endAnchoredPos;
                }

                // 透明淡出進度（獨立計時）
                if (elapsed >= fadeDelay)
                {
                    float fadeElapsed = elapsed - fadeDelay;
                    float fadeT = fadeDuration > 0f ? Mathf.Clamp01(fadeElapsed / fadeDuration) : 1f;
                    float smoothFadeT = Mathf.SmoothStep(0f, 1f, fadeT);
                    canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, smoothFadeT);
                }

                yield return null;
            }

            // 確保最終位置與透明度精確到位
            if (rectTransform != null)
                rectTransform.anchoredPosition = endAnchoredPos;
            else
                transform.localPosition = endAnchoredPos;
            canvasGroup.alpha = targetAlpha;

            // 4. 動畫結束後：執行入包、提示與銷毀
            CompletePickup(inventoryUI, validEntries);
        }

        private void CompletePickup(InventoryUI inventoryUI, List<(ItemData data, int qty)> validEntries)
        {
            // 逐一放入背包並顯示提示面板
            if (inventoryUI != null && validEntries != null)
            {
                foreach (var (data, qty) in validEntries)
                {
                    inventoryUI.AddItemToSlot(data, qty);

                    if (PickupNotificationUI.Instance != null)
                        PickupNotificationUI.Instance.ShowNotification(data, qty);
                }
            }

            // 觸發拾取後事件
            onPickedUp?.Invoke();

            Destroy(gameObject);
        }
    }
}
