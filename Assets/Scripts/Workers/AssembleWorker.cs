using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// کارگر اسمبلی: از کانترها و استیشن نان برمی‌دارد، اسمبل می‌کند و تحویل می‌دهد
public class AssembleWorker : WorkerBase
{
    [Serializable]
    public class ItemSource
    {
        public ItemType type;
        public ItemSpawnerStation spawner;
        public Transform standPoint;
    }

    [Header("Stations")]
    [SerializeField] private QueueManager queueManager;
    [SerializeField] private BurgerAssemblyStation assemblyStation;
    [SerializeField] private DeliveryStation deliveryStation;
    [SerializeField] private PlayerPickup playerPickup;

    [Header("Counters (جدید)")]
    [SerializeField] private IngredientCounter pattyCounter;
    [SerializeField] private Transform pattyCounterPoint;
    [SerializeField] private IngredientCounter cutCounter;
    [SerializeField] private Transform cutCounterPoint;

    [Header("Sources")]
    [SerializeField] private ItemSource bottomBunSource;
    [SerializeField] private ItemSource topBunSource;
    [SerializeField] private ItemSource sodaSource;

    [Header("Points")]
    [SerializeField] private Transform assemblyPoint;
    [SerializeField] private Transform deliveryPoint;

    [Header("Burger")]
    [SerializeField] private float burgerCarryScale = 0.45f;

    private GameObject carriedBurger;

    protected override bool IsCarryingSomething => carried.Count > 0 || carriedBurger != null;

    protected override bool RefsOk() =>
        queueManager != null && assemblyStation != null && deliveryStation != null &&
        pattyCounter != null && cutCounter != null;

    private Transform AssemblyStand =>
        assemblyPoint != null ? assemblyPoint : assemblyStation.transform;

    private Transform DeliveryStand =>
        deliveryPoint != null ? deliveryPoint : deliveryStation.transform;

    // =========================================================
    // تصمیم اصلی
    // =========================================================
    protected override IEnumerator Tick()
    {
        CustomerAI customer = queueManager.GetFirstCustomer();
        BurgerOrder order = customer != null ? customer.CurrentOrder : null;

        if (carriedBurger != null)
        {
            yield return DeliverBurger(customer, order);
            yield break;
        }

        if (order == null)
        {
            ReturnHand();
            yield break;
        }

        // نوشابه‌ای که دستم است
        if (carried.Count > 0 && TypeOf(carried[0]) == ItemType.Soda)
        {
            yield return DeliverSoda(customer);
            yield break;
        }

        // برگر روی سینی است یا دست پلیر → فقط نوشابه
        if (BurgerOnTray() || PlayerHoldingBurger())
        {
            ReturnHand();

            if (NeedsSoda(customer))
                yield return FetchSoda(customer);

            yield break;
        }

        List<ItemType> onTable = assemblyStation.GetAssembledTypes();

        // میز با سفارش فعلی نمی‌خواند → مواد را به کانتر برگردان (بدون سطل آشغال)
        if (!TableMatches(order))
        {
            yield return MoveTo(AssemblyStand, () => !TableMatches(order));
            if (arrived) ClearTable();
            yield break;
        }

        if (assemblyStation.IsBurgerClosed)
        {
            yield return TakeBurger(order);
            yield break;
        }

        if (!HandMatches(order, onTable.Count))
        {
            ReturnHand();
            yield break;
        }

        yield return CollectLayers(order);

        if (carried.Count > 0)
            yield return PlaceLayers(order);
        else if (NeedsSoda(customer))
            yield return FetchSoda(customer); // تا ماده برسد، نوشابه را ببر
    }

    // =========================================================
    // اسمبل
    // =========================================================
    private IEnumerator CollectLayers(BurgerOrder order)
    {
        while (carried.Count < carryCapacity)
        {
            int index = assemblyStation.GetAssembledTypes().Count + carried.Count;

            if (index >= order.items.Count)
                yield break;

            ItemType type = order.items[index];

            if (!IsAvailable(type))
                yield break; // با همین‌هایی که دارم برو بچین

            yield return MoveTo(StandFor(type), () => IsAvailable(type));
            if (!arrived) yield break;

            // شاید پلیر در این فاصله همین لایه را گذاشته
            if (assemblyStation.GetAssembledTypes().Count + carried.Count != index)
                yield break;

            GameObject item = TakeItem(type);
            if (item == null) yield break;

            AddToHand(item);
        }
    }

    private IEnumerator PlaceLayers(BurgerOrder order)
    {
        yield return MoveTo(AssemblyStand);
        if (!arrived) yield break;

        while (carried.Count > 0)
        {
            int index = assemblyStation.GetAssembledTypes().Count;

            // فقط لایه‌ی درست را بگذار
            if (index >= order.items.Count || TypeOf(carried[0]) != order.items[index])
                break;

            if (!assemblyStation.TryPlaceItemFromWorker(carried[0]))
                break;

            carried.RemoveAt(0);
        }

        ReturnHand(); // اگر پلیر زودتر چیده باشد، مال من برمی‌گردد به کانتر
    }

    private bool TableMatches(BurgerOrder order)
    {
        List<ItemType> table = assemblyStation.GetAssembledTypes();

        if (table.Count > order.items.Count)
            return false;

        for (int i = 0; i < table.Count; i++)
            if (table[i] != order.items[i]) return false;

        // برگر بسته‌شده باید کامل باشد
        return !assemblyStation.IsBurgerClosed || table.Count == order.items.Count;
    }

    private bool HandMatches(BurgerOrder order, int start)
    {
        for (int i = 0; i < carried.Count; i++)
        {
            int index = start + i;

            if (index >= order.items.Count || TypeOf(carried[i]) != order.items[index])
                return false;
        }

        return true;
    }

    private void ClearTable()
    {
        foreach (ItemType type in assemblyStation.GetAssembledTypes())
            ReturnToCounter(type);

        assemblyStation.ResetAssembly();
    }

    // =========================================================
    // منبع هر ماده
    // =========================================================
    private IngredientCounter CounterFor(ItemType type)
    {
        if (pattyCounter.Accepts(type)) return pattyCounter;
        if (cutCounter.Accepts(type)) return cutCounter;
        return null;
    }

    private ItemSource SourceFor(ItemType type)
    {
        if (type == ItemType.BunBottem) return bottomBunSource;
        if (type == ItemType.BunTop) return topBunSource;
        return null;
    }

    private bool IsAvailable(ItemType type)
    {
        if (SourceFor(type) != null) return true;

        IngredientCounter counter = CounterFor(type);
        return counter != null && counter.Count(type) > 0;
    }

    private Transform StandFor(ItemType type)
    {
        ItemSource source = SourceFor(type);

        if (source != null)
            return source.standPoint != null ? source.standPoint : source.spawner.transform;

        bool isPatty = CounterFor(type) == pattyCounter;
        Transform point = isPatty ? pattyCounterPoint : cutCounterPoint;

        return point != null ? point : CounterFor(type).transform;
    }

    private GameObject TakeItem(ItemType type)
    {
        ItemSource source = SourceFor(type);

        if (source != null)
            return source.spawner.CreateItemForWorker();

        IngredientCounter counter = CounterFor(type);
        return counter != null ? counter.Take(type) : null;
    }

    private void ReturnToCounter(ItemType type)
    {
        IngredientCounter counter = CounterFor(type);
        if (counter != null) counter.AddNew(type);
    }

    // دست را خالی کن: مواد به کانتر برمی‌گردند، نان و نوشابه (بی‌نهایت) حذف می‌شوند
    private void ReturnHand()
    {
        foreach (GameObject item in carried)
        {
            if (item == null) continue;

            IngredientCounter counter = CounterFor(TypeOf(item));

            if (counter != null)
            {
                Detach(item);
                counter.Add(item);
            }
            else
            {
                Destroy(item);
            }
        }

        carried.Clear();
        UpdateCarryAnim();
    }

    // =========================================================
    // تحویل
    // =========================================================
    private IEnumerator TakeBurger(BurgerOrder order)
    {
        ReturnHand();

        yield return MoveTo(AssemblyStand,
            () => assemblyStation.IsBurgerClosed && !PlayerHoldingBurger());

        if (!arrived || !assemblyStation.IsBurgerClosed || !TableMatches(order))
            yield break;

        carriedBurger = assemblyStation.TakeCompletedBurgerForWorker();
        if (carriedBurger == null) yield break;

        AttachToHand(carriedBurger, 0);
        carriedBurger.transform.localScale = Vector3.one * burgerCarryScale;
        UpdateCarryAnim();
    }

    private IEnumerator DeliverBurger(CustomerAI customer, BurgerOrder order)
    {
        // مشتری نداریم → برگر را نگه دار
        if (order == null) yield break;

        Burger burger = carriedBurger.GetComponent<Burger>();

        // پلیر خودش سفارش را داده و برگر من به سفارش بعدی نمی‌خورد → مواد را برگردان
        if (burger == null || !SameItems(burger.items, order.items))
        {
            DiscardBurger(burger);
            yield break;
        }

        if (!CanDeliverBurger(customer))
        {
            if (BurgerOnTray()) DiscardBurger(burger);
            yield break;
        }

        yield return MoveTo(DeliveryStand, () => CanDeliverBurger(customer));
        if (!arrived) yield break;

        if (deliveryStation.TryDeliverBurgerFromWorker(carriedBurger, customer))
            carriedBurger = null;

        UpdateCarryAnim();
    }

    private void DiscardBurger(Burger burger)
    {
        if (burger != null)
            foreach (ItemType type in burger.items)
                ReturnToCounter(type);

        Destroy(carriedBurger);
        carriedBurger = null;
        UpdateCarryAnim();
    }

    private IEnumerator FetchSoda(CustomerAI customer)
    {
        if (sodaSource == null || sodaSource.spawner == null)
            yield break;

        ReturnHand();

        Transform stand = sodaSource.standPoint != null
            ? sodaSource.standPoint
            : sodaSource.spawner.transform;

        yield return MoveTo(stand, () => NeedsSoda(customer));
        if (!arrived) yield break;

        AddToHand(sodaSource.spawner.CreateItemForWorker());
    }

    private IEnumerator DeliverSoda(CustomerAI customer)
    {
        if (!NeedsSoda(customer))
        {
            DestroyHand();
            yield break;
        }

        yield return MoveTo(DeliveryStand, () => NeedsSoda(customer));
        if (!arrived) yield break;

        if (deliveryStation.TryDeliverSodaFromWorker(carried[0], customer))
            carried.RemoveAt(0);

        UpdateCarryAnim();
    }

    // =========================================================
    // وضعیت‌ها
    // =========================================================
    private bool BurgerOnTray()
    {
        DeliveryTray tray = deliveryStation.GetCurrentTray();
        return tray != null && tray.ContainsBurger();
    }

    private bool CanDeliverBurger(CustomerAI customer) =>
        customer != null && customer == queueManager.GetFirstCustomer() &&
        customer.NeedsBurger && !BurgerOnTray() && !PlayerHoldingBurger();

    private bool NeedsSoda(CustomerAI customer)
    {
        if (customer == null || customer != queueManager.GetFirstCustomer() || !customer.NeedsSoda)
            return false;

        DeliveryTray tray = deliveryStation.GetCurrentTray();
        if (tray != null && tray.ContainsSoda())
            return false;

        return playerPickup == null || !playerPickup.HasItem(ItemType.Soda);
    }

    private bool PlayerHoldingBurger() => playerPickup != null && playerPickup.HasBurger();

    private static bool SameItems(List<ItemType> a, List<ItemType> b)
    {
        if (a == null || b == null || a.Count != b.Count)
            return false;

        for (int i = 0; i < a.Count; i++)
            if (a[i] != b[i]) return false;

        return true;
    }
}
