using System.Collections.Generic;
using UnityEngine;

public class OrderManager : MonoBehaviour
{
    [Header("Orders")]
    [SerializeField] private BurgerOrder[] availableOrders;

    [Header("Queue")]
    [SerializeField] private QueueManager queueManager;

    [Header("Soda")]
    [SerializeField] private string sodaZoneId = "Zone_SodaStation";

    [Range(0f, 1f)]
    [SerializeField] private float sodaOrderChance = 0.4f;

    [Header("VIP Orders")]
    [SerializeField] private BurgerOrder[] vipOrders;

    private BurgerOrder lastOrder;

    private void OnEnable()
    {
        if (queueManager != null)
            queueManager.OnQueueChanged += AssignOrderToFirstCustomer;

        AssignOrderToFirstCustomer();
    }

    private void OnDisable()
    {
        if (queueManager != null)
            queueManager.OnQueueChanged -= AssignOrderToFirstCustomer;
    }

    private void AssignOrderToFirstCustomer()
    {
        if (queueManager == null)
            return;

        CustomerAI customer =
            queueManager.GetFirstCustomer();

        // صف خالی است → کاری نکن (قبلاً اینجا خطا می‌داد)
        if (customer == null)
            return;

        // مشتری‌ای که سفارش دارد دوباره سفارش نمی‌گیرد
        if (customer.CurrentOrder != null)
            return;

        BurgerOrder baseOrder = customer.IsVIP
            ? PickVipOrder()
            : PickOrder();

        if (baseOrder == null)
        {
            Debug.LogWarning("هیچ سفارشِ بازی وجود ندارد؛ requiredZoneIds سفارش‌ها را چک کن");
            return;
        }

        BurgerOrder runtimeOrder = Instantiate(baseOrder);
        runtimeOrder.name = baseOrder.name + "_Runtime";

        runtimeOrder.wantsSoda = false;

        if (IsSodaUnlocked())
        {
            runtimeOrder.wantsSoda =
                Random.value < sodaOrderChance;
        }

        customer.SetOrder(runtimeOrder);
    }

    private bool IsSodaUnlocked()
    {
        if (SaveManager.Instance == null)
            return false;

        if (string.IsNullOrEmpty(sodaZoneId))
            return false;

        return SaveManager.Instance.IsZoneUnlocked(
            sodaZoneId
        );
    }

    private BurgerOrder PickOrder()
    {
        return PickFrom(availableOrders);
    }

    private BurgerOrder PickVipOrder()
    {
        BurgerOrder selected = PickFrom(vipOrders);
        return selected != null ? selected : PickOrder();
    }

    // فقط از سفارش‌هایی که موادشان باز شده انتخاب می‌کند
    private BurgerOrder PickFrom(BurgerOrder[] orders)
    {
        if (orders == null)
            return null;

        List<BurgerOrder> open = new List<BurgerOrder>();

        foreach (BurgerOrder order in orders)
        {
            if (order != null && IsOrderUnlocked(order))
                open.Add(order);
        }

        if (open.Count == 0)
            return null;

        // دو بار پشت سر هم یک سفارش نده
        if (open.Count > 1)
            open.Remove(lastOrder);

        lastOrder = open[Random.Range(0, open.Count)];
        return lastOrder;
    }

    private bool IsOrderUnlocked(BurgerOrder order)
    {
        if (order.requiredZoneIds == null)
            return true;

        foreach (string zoneId in order.requiredZoneIds)
        {
            if (string.IsNullOrEmpty(zoneId))
                continue;

            if (SaveManager.Instance == null || !SaveManager.Instance.IsZoneUnlocked(zoneId))
                return false;
        }

        return true;
    }
}
