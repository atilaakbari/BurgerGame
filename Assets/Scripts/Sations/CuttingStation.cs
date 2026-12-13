using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CuttingStation : MonoBehaviour
{
    [System.Serializable]
    public class CuttingRecipe
    {
        public ItemType inputType;
        public GameObject outputPrefab;
        [Min(1)] public int outputCount = 1;
        public float cuttingTime = 3f;
        public Vector3 inputScaleOnBoard = Vector3.one;
        public Vector3 outputScaleOnBoard = Vector3.one;
    }

    [Header("Player")]
    [SerializeField] private PlayerPickup playerPickup;

    [Header("Slots (دو تا تخته برش)")]
    [SerializeField] private CuttingSlot[] slots;

    [Header("Recipes")]
    [SerializeField] private CuttingRecipe[] recipes;

    [Header("Pickup Buttons")]
    [SerializeField] private GameObject[] pickupButtons;

    [Header("Pickup Button Icons (هم‌ایندکس با pickupButtons)")]
    [SerializeField] private Image[] pickupButtonIcons;

    [Header("Item Icons (همون چیزی که تو OrderUI هم استفاده کردی)")]
    [SerializeField] private List<ItemIconData> itemIcons;

    [Header("Button Layout (وسط‌چین کردن دکمه‌های فعال)")]
    [SerializeField] private float buttonSpacing = 20f;   // فاصله بین دکمه‌ها
    [SerializeField] private float buttonWidth = 100f;    // عرض واقعی دکمه‌هات رو اینجا بذار


    private bool playerInside;

    private void Start()
    {
        if (pickupButtons != null)
            for (int i = 0; i < pickupButtons.Length; i++)
                if (pickupButtons[i] != null) pickupButtons[i].SetActive(false);
    }

    private void Update()
    {
        RefreshPickupButtons();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        TryPlaceItem();
        RefreshPickupButtons();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        RefreshPickupButtons();
    }

    public void OnPickupButtonPressed(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= slots.Length) return;

        CuttingSlot readySlot = GetActiveReadySlot(slotIndex);
        if (readySlot == null) return;

        TakeOneOutput(readySlot);
        RefreshPickupButtons();
    }

    private void RefreshPickupButtons()
    {
        
        if (pickupButtons == null || slots == null) return;

        for (int i = 0; i < pickupButtons.Length; i++)
        {
            if (pickupButtons[i] == null) continue;

            CuttingSlot slot = GetActiveReadySlot(i);
            bool show = playerInside && slot != null;
            pickupButtons[i].SetActive(show);

            // اضافه شد: آیکونِ همون چیزی که بریده شده رو رو دکمه بذار
            if (show && pickupButtonIcons != null && i < pickupButtonIcons.Length && pickupButtonIcons[i] != null)
            {
                Sprite sprite = GetIconSprite(slot.GetReadyItemType());

                if (sprite != null)
                    pickupButtonIcons[i].sprite = sprite;
            }
        }
    }

    private Sprite GetIconSprite(ItemType type)
    {
        if (itemIcons == null)
            return null;

        foreach (ItemIconData data in itemIcons)
        {
            if (data.type == type)
                return data.sprite;
        }

        return null;
    }

    // ========== انتقال وضعیت ==========
    public List<CuttingSlot.SlotState> CaptureAllActiveStates()
    {
        List<CuttingSlot.SlotState> states = new List<CuttingSlot.SlotState>();
        foreach (CuttingSlot slot in slots)
        {
            if (slot != null && slot.gameObject.activeInHierarchy)
                states.Add(slot.CaptureState());
        }
        return states;
    }

    public void RestoreStates(List<CuttingSlot.SlotState> states)
    {
        if (states == null || states.Count == 0) return;

        List<CuttingSlot> activeSlots = new List<CuttingSlot>();
        foreach (CuttingSlot slot in slots)
        {
            if (slot != null && slot.gameObject.activeInHierarchy)
            {
                slot.ResetSlot();
                activeSlots.Add(slot);
            }
        }

        int targetIndex = 0;
        for (int i = 0; i < states.Count; i++)
        {
            if (states[i].type == CuttingSlot.SlotStateType.Empty) continue;

            if (targetIndex >= activeSlots.Count) break;

            CuttingRecipe recipe = FindRecipe(states[i].inputType);
            activeSlots[targetIndex].ApplyState(states[i], recipe);
            targetIndex++;
        }

        RefreshPickupButtons();
    }

    private CuttingSlot GetActiveReadySlot(int index)
    {
        if (index < 0 || index >= slots.Length) return null;
        return slots[index].gameObject.activeInHierarchy && slots[index].IsReady ? slots[index] : null;
    }

    private CuttingSlot GetActiveEmptySlot()
    {
        foreach (CuttingSlot slot in slots)
        {
            if (slot != null && slot.gameObject.activeInHierarchy && slot.IsEmpty)
                return slot;
        }
        return null;
    }

    private CuttingRecipe FindRecipe(ItemType type)
    {
        if (recipes == null) return null;
        foreach (CuttingRecipe r in recipes)
            if (r != null && r.inputType == type)
                return r;
        return null;
    }

    private void TryPlaceItem()
    {
        if (playerPickup == null) return;

        GameObject topItem = playerPickup.GetTopItem();
        if (topItem == null) return;

        Item itemData = topItem.GetComponent<Item>();
        if (itemData == null) return;

        CuttingRecipe recipe = FindRecipe(itemData.Type);
        if (recipe == null)
        {
            Debug.Log("این آیتم را نمی‌توان برش داد!");
            return;
        }

        CuttingSlot emptySlot = GetActiveEmptySlot();
        if (emptySlot == null)
        {
            Debug.Log("همه اسلات‌ها شلوغ هستند!");
            return;
        }

        GameObject inputItem = playerPickup.RemoveTopItem();
        if (inputItem == null) return;

        emptySlot.TryStartCutting(inputItem, recipe);
    }

    private void TakeOneOutput(CuttingSlot slot)
    {
        if (playerPickup == null || !playerPickup.HasSpace)
        {
            Debug.Log("انبار پر است!");
            return;
        }

        if (!slot.TryTakeOneOutput(out GameObject outputItem))
            return;

        bool success = playerPickup.TryPickup(outputItem);

        if (!success)
        {
            Destroy(outputItem);
            Debug.Log("نمی‌توان برش را برداشت!");
        }
    }

    // =========================================================
    // Worker API
    // =========================================================

    public int GetEmptySlotCount()
    {
        int count = 0;
        if (slots == null) return 0;

        foreach (CuttingSlot slot in slots)
        {
            if (slot != null &&
                slot.gameObject.activeInHierarchy &&
                slot.IsEmpty)
                count++;
        }
        return count;
    }

    public bool CanCut(ItemType type)
    {
        return FindRecipe(type) != null;
    }

    public CuttingRecipe GetRecipe(ItemType type)
    {
        return FindRecipe(type);
    }

    /// <summary>
    /// تایپ داخل سفارش (مثلاً Lettuce_Cut) را به ورودی برش (Lettuce) تبدیل می‌کند
    /// </summary>
    public ItemType GetCutInputFromOrderItem(ItemType orderItem)
    {
        switch (orderItem)
        {
            case ItemType.Lettuce_Cut: return ItemType.Lettuce;
            case ItemType.Tomato_Cut:  return ItemType.Tomato;
            case ItemType.Onion_Cut:   return ItemType.Onion;
            case ItemType.Cheese_Cut:  return ItemType.Cheese;

            // اگر خود خام هم در سفارش بود
            case ItemType.Lettuce:
            case ItemType.Tomato:
            case ItemType.Onion:
            case ItemType.Cheese:
                return orderItem;

            default:
                return ItemType.None;
        }
    }

    public ItemType GetOutputType(ItemType input)
    {
        CuttingRecipe recipe = FindRecipe(input);
        if (recipe == null || recipe.outputPrefab == null) return ItemType.None;

        Item data = recipe.outputPrefab.GetComponent<Item>();
        return data != null ? data.Type : ItemType.None;
    }

    // چند عدد از این خروجی روی تخته‌های فعال هست (آماده یا در حال برش)
    public int CountOnBoards(ItemType output)
    {
        int count = 0;
        if (slots == null) return 0;

        foreach (CuttingSlot slot in slots)
        {
            if (slot != null && slot.gameObject.activeInHierarchy &&
                slot.GetPendingOutputType() == output)
                count += slot.PendingCount;
        }
        return count;
    }

    public bool TryPlaceItemFromWorker(GameObject inputItem)
    {
        if (inputItem == null) return false;

        Item itemData = inputItem.GetComponent<Item>();
        if (itemData == null) return false;

        CuttingRecipe recipe = FindRecipe(itemData.Type);
        if (recipe == null) return false;

        CuttingSlot emptySlot = GetActiveEmptySlot();
        if (emptySlot == null) return false;

        inputItem.transform.SetParent(null);
        return emptySlot.TryStartCutting(inputItem, recipe);
    }

    public bool HasReadyOutput(ItemType type)
    {
        if (slots == null) return false;
        foreach (var s in slots)
        {
            if (s != null && s.gameObject.activeInHierarchy &&
                s.IsReady && s.GetReadyItemType() == type)
                return true;
        }
        return false;
    }

    public bool TryTakeOutputForWorker(ItemType type, out GameObject output)
    {
        output = null;
        if (slots == null) return false;

        foreach (var s in slots)
        {
            if (s == null || !s.gameObject.activeInHierarchy || !s.IsReady)
                continue;
            if (s.GetReadyItemType() != type)
                continue;

            if (s.TryTakeOneOutput(out output))
                return output != null;
        }
        return false;
    }

}