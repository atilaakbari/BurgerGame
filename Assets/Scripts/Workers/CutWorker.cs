using System;
using System.Collections;
using UnityEngine;

// کارگر برش: فقط کانتر مواد برش‌خورده را پر نگه می‌دارد
// ترتیب برداشتن خام: آیتم سفارش نفر اول ← چیزی که دست پلیر نیست ← بیشترین کمبود
public class CutWorker : WorkerBase
{
    [Serializable]
    public class IngredientSource
    {
        public ItemType type;                 // خام: Lettuce, Tomato, ...
        public ItemSpawnerStation spawner;
        public Transform standPoint;
    }

    [Header("Stations")]
    [SerializeField] private CuttingStation cuttingStation;
    [SerializeField] private QueueManager queueManager;
    [SerializeField] private IngredientCounter counter;      // جدید
    [SerializeField] private PlayerPickup playerPickup;      // جدید (اختیاری)

    [Header("منابع مواد خام (Lettuce / Tomato / Onion / Cheese)")]
    [SerializeField] private IngredientSource[] ingredientSources;

    [Header("Points")]
    [SerializeField] private Transform cuttingPoint;
    [SerializeField] private Transform counterPoint;         // جدید

    protected override bool RefsOk() =>
        cuttingStation != null && counter != null && ingredientSources != null;

    protected override IEnumerator Tick()
    {
        if (carried.Count > 0)
        {
            if (counter.Accepts(TypeOf(carried[0])))
                yield return DepositTo(counter, counterPoint);
            else
                yield return PlaceRaw();

            yield break;
        }

        ItemType ready = FindCollectableOutput();

        if (ready != ItemType.None)
        {
            yield return CollectOutput(ready);
            yield break;
        }

        if (cuttingStation.GetEmptySlotCount() > 0)
            yield return FetchRaw();
    }

    // =========================================================
    // تصمیم‌ها
    // =========================================================

    // چند برش دیگر از این ماده لازم است؟ (کانتر + تخته‌ها + دست خودم)
    private int Deficit(IngredientSource source)
    {
        // منبع قفل (آبجکت خاموش) یعنی این ماده هنوز باز نشده
        if (source == null || source.spawner == null || !source.spawner.gameObject.activeInHierarchy)
            return 0;

        ItemType output = cuttingStation.GetOutputType(source.type);

        if (output == ItemType.None || !counter.Accepts(output))
            return 0;

        int inHand = 0;
        foreach (GameObject item in carried)
            if (TypeOf(item) == source.type) inHand++;

        return counter.Missing(output) - cuttingStation.CountOnBoards(output) - inHand;
    }

    private bool AnyDeficit()
    {
        foreach (IngredientSource source in ingredientSources)
            if (Deficit(source) > 0) return true;

        return false;
    }

    private bool CanCollect(ItemType output)
    {
        if (!cuttingStation.HasReadyOutput(output) || !counter.Accepts(output))
            return false;

        // اسلات کانتر پر است ولی تخته‌ها بند آمده‌اند و چیز دیگری کم است → +1 مجاز
        return counter.HasRoom(output) ||
               (cuttingStation.GetEmptySlotCount() == 0 && AnyDeficit());
    }

    private ItemType FindCollectableOutput()
    {
        foreach (IngredientSource source in ingredientSources)
        {
            if (source == null) continue;

            ItemType output = cuttingStation.GetOutputType(source.type);

            if (output != ItemType.None && CanCollect(output))
                return output;
        }

        return ItemType.None;
    }

    private IngredientSource PickSource()
    {
        CustomerAI customer = queueManager != null ? queueManager.GetFirstCustomer() : null;
        BurgerOrder order = customer != null ? customer.CurrentOrder : null;

        IngredientSource best = null;
        float bestScore = 0f;

        foreach (IngredientSource source in ingredientSources)
        {
            int deficit = Deficit(source);
            if (deficit <= 0) continue;

            ItemType output = cuttingStation.GetOutputType(source.type);
            float score = (float)deficit / Mathf.Max(1, counter.Capacity);

            // سفارش فعلی به این ماده نیاز دارد و کانتر خالی است
            if (order != null && order.items.Contains(output) && counter.Count(output) == 0)
                score += 10f;

            // اگر دست پلیر است، احتمالاً خودش می‌برد → اولویت پایین‌تر
            if (playerPickup != null &&
                (playerPickup.HasItem(source.type) || playerPickup.HasItem(output)))
                score *= 0.1f;

            if (score > bestScore)
            {
                bestScore = score;
                best = source;
            }
        }

        return best;
    }

    // =========================================================
    // کارها
    // =========================================================
    private IEnumerator FetchRaw()
    {
        int maxTake = Mathf.Min(carryCapacity, cuttingStation.GetEmptySlotCount());

        while (carried.Count < maxTake)
        {
            IngredientSource source = PickSource();
            if (source == null) yield break;

            Transform stand = source.standPoint != null
                ? source.standPoint
                : source.spawner.transform;

            yield return MoveTo(stand, () => Deficit(source) > 0);
            if (!arrived) yield break;

            GameObject item = source.spawner.CreateItemForWorker();
            if (item == null) yield break;

            AddToHand(item);
        }
    }

    private IEnumerator PlaceRaw()
    {
        if (cuttingStation.GetEmptySlotCount() <= 0)
        {
            // تخته‌ای آماده است و جلوی کار را گرفته → خام را برگردان تا دستت آزاد شود
            if (FindAnyReadyOutput() != ItemType.None)
            {
                IngredientSource source = FindSource(TypeOf(carried[0]));
                Transform stand = cuttingPoint;
                if (source != null && source.standPoint != null) stand = source.standPoint;

                yield return MoveTo(stand);
                if (arrived) DestroyHand();
            }
            else
            {
                yield return MoveTo(cuttingPoint);
            }

            yield break;
        }

        yield return MoveTo(cuttingPoint);
        if (!arrived) yield break;

        for (int i = carried.Count - 1; i >= 0; i--)
        {
            if (!cuttingStation.TryPlaceItemFromWorker(carried[i]))
                break;

            carried.RemoveAt(i);
        }
    }

    private IEnumerator CollectOutput(ItemType output)
    {
        yield return MoveTo(cuttingPoint, () => CanCollect(output));
        if (!arrived) yield break;

        while (carried.Count < carryCapacity &&
               cuttingStation.TryTakeOutputForWorker(output, out GameObject item))
        {
            AddToHand(item);
        }
    }

    private ItemType FindAnyReadyOutput()
    {
        foreach (IngredientSource source in ingredientSources)
        {
            if (source == null) continue;

            ItemType output = cuttingStation.GetOutputType(source.type);

            if (counter.Accepts(output) && cuttingStation.HasReadyOutput(output))
                return output;
        }

        return ItemType.None;
    }

    private IngredientSource FindSource(ItemType type)
    {
        foreach (IngredientSource source in ingredientSources)
            if (source != null && source.type == type) return source;

        return null;
    }
}
