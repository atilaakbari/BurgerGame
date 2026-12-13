using System;
using System.Collections.Generic;
using UnityEngine;

// کانتر واسط بین کارگرها (و پلیر). یک اسکریپت برای هر دو کانتر:
//  - کانتر پتی: یک اسلات CookedPatty
//  - کانتر برش: اسلات‌های Lettuce_Cut / Tomato_Cut / Cheese_Cut
// روی همین آبجکت یک Collider با Is Trigger لازم است
public class IngredientCounter : MonoBehaviour
{
    [Serializable]
    public class CounterSlot
    {
        public ItemType type;
        [Tooltip("برای وقتی که مواد میز اسمبل به کانتر برمی‌گردد")]
        public GameObject itemPrefab;
        public Transform stackPoint;
        [Tooltip("دکمه‌ی برداشتن توسط پلیر (اختیاری)")]
        public GameObject takeButton;

        private List<GameObject> items;
        public List<GameObject> Items => items ?? (items = new List<GameObject>());
    }

    [SerializeField] private PlayerPickup playerPickup;
    [SerializeField] private CounterSlot[] slots;

    [Header("ظرفیت هر اسلات (IngredientCounterUpgrade آن را عوض می‌کند)")]
    [Min(1)]
    [SerializeField] private int capacity = 2;
    [SerializeField] private float stackStep = 0.12f;

    private bool playerInside;

    public int Capacity => capacity;

    private void Update()
    {
        if (slots == null) return;

        foreach (CounterSlot slot in slots)
        {
            if (slot.takeButton != null)
                slot.takeButton.SetActive(playerInside && slot.Items.Count > 0);
        }
    }

    // =========================================================
    // API
    // =========================================================
    public bool Accepts(ItemType type) => FindSlot(type) != null;

    public int Count(ItemType type)
    {
        CounterSlot slot = FindSlot(type);
        return slot != null ? slot.Items.Count : 0;
    }

    public int Missing(ItemType type) =>
        Accepts(type) ? Mathf.Max(0, capacity - Count(type)) : 0;

    public bool HasRoom(ItemType type) => Missing(type) > 0;

    public void SetCapacity(int value) => capacity = Mathf.Max(1, value);

    // کارگر همیشه می‌تواند بگذارد (حتی بیشتر از ظرفیت → +1)
    public bool Add(GameObject item)
    {
        if (item == null) return false;

        Item data = item.GetComponent<Item>();
        CounterSlot slot = data != null ? FindSlot(data.Type) : null;

        if (slot == null || slot.stackPoint == null) return false;

        item.transform.SetParent(slot.stackPoint, true);
        item.transform.position = slot.stackPoint.position + Vector3.up * (slot.Items.Count * stackStep);
        item.transform.rotation = slot.stackPoint.rotation;

        Rigidbody rb = item.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        Collider col = item.GetComponent<Collider>();
        if (col != null) col.enabled = false;

        slot.Items.Add(item);
        return true;
    }

    public void AddNew(ItemType type)
    {
        CounterSlot slot = FindSlot(type);

        if (slot != null && slot.itemPrefab != null)
            Add(Instantiate(slot.itemPrefab));
    }

    public GameObject Take(ItemType type)
    {
        CounterSlot slot = FindSlot(type);

        if (slot == null || slot.Items.Count == 0) return null;

        int last = slot.Items.Count - 1;
        GameObject item = slot.Items[last];
        slot.Items.RemoveAt(last);

        if (item != null)
            item.transform.SetParent(null, true);

        return item;
    }

    // =========================================================
    // پلیر
    // =========================================================
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        DepositFromPlayer();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
    }

    // پلیر با ورود، آیتم‌های مناسب را تا سقف ظرفیت می‌گذارد
    private void DepositFromPlayer()
    {
        if (playerPickup == null || slots == null) return;

        foreach (CounterSlot slot in slots)
        {
            while (HasRoom(slot.type) && playerPickup.HasItem(slot.type))
            {
                GameObject item = playerPickup.RemoveItem(slot.type);
                if (item == null || !Add(item)) break;
            }
        }
    }

    // OnClick دکمه‌ها؛ عدد = شماره‌ی اسلات
    public void OnTakeButtonPressed(int slotIndex)
    {
        if (!playerInside || playerPickup == null || !playerPickup.HasSpace) return;
        if (slots == null || slotIndex < 0 || slotIndex >= slots.Length) return;

        ItemType type = slots[slotIndex].type;
        GameObject item = Take(type);

        if (item != null && !playerPickup.TryPickup(item))
            Add(item); // دست پلیر پر است (مثلاً برگر دارد)
    }

    private CounterSlot FindSlot(ItemType type)
    {
        if (slots == null) return null;

        foreach (CounterSlot slot in slots)
            if (slot != null && slot.type == type) return slot;

        return null;
    }
}
