using System.Collections;
using UnityEngine;

// کارگر پخت: فقط کانتر پتی را پر نگه می‌دارد
public class CookWorker : WorkerBase
{
    [Header("Stations")]
    [SerializeField] private ItemSpawnerStation meatSpawner;
    [SerializeField] private CookingStation cookingStation;
    [SerializeField] private IngredientCounter counter;      // جدید

    [Header("Points")]
    [SerializeField] private Transform storagePoint;
    [SerializeField] private Transform cookingPoint;
    [SerializeField] private Transform counterPoint;         // جدید

    protected override bool RefsOk() =>
        meatSpawner != null && cookingStation != null && counter != null;

    private bool CanCollect() =>
        cookingStation.HasReadyCookedPatty() && counter.HasRoom(ItemType.CookedPatty);

    // چند پتی خام دیگر لازم است؟
    private int RawNeeded()
    {
        int demand = counter.Missing(ItemType.CookedPatty) - cookingStation.GetOccupiedSlotCount();
        return Mathf.Max(0, Mathf.Min(demand, cookingStation.GetEmptySlotCount()));
    }

    protected override IEnumerator Tick()
    {
        if (carried.Count > 0)
        {
            if (TypeOf(carried[0]) == ItemType.CookedPatty)
                yield return DepositTo(counter, counterPoint);
            else
                yield return PlaceRaw();

            yield break;
        }

        if (CanCollect())
            yield return CollectCooked();
        else if (RawNeeded() > 0)
            yield return FetchRaw();
    }

    private IEnumerator FetchRaw()
    {
        yield return MoveTo(storagePoint, () => RawNeeded() > 0);
        if (!arrived) yield break;

        int amount = Mathf.Min(carryCapacity, RawNeeded());

        for (int i = 0; i < amount; i++)
            AddToHand(meatSpawner.CreateItemForWorker());
    }

    private IEnumerator PlaceRaw()
    {
        if (cookingStation.GetEmptySlotCount() <= 0)
        {
            // تابه‌ها پر شده‌اند ولی پتی آماده باید برداشته شود → گوشت خام را برگردان
            if (CanCollect())
            {
                yield return MoveTo(storagePoint);
                if (arrived) DestroyHand();
            }
            else
            {
                yield return MoveTo(cookingPoint);
            }

            yield break;
        }

        yield return MoveTo(cookingPoint);
        if (!arrived) yield break;

        for (int i = carried.Count - 1; i >= 0; i--)
        {
            if (!cookingStation.TryPlaceRawPattyFromWorker(carried[i]))
                break;

            carried.RemoveAt(i);
        }
    }

    private IEnumerator CollectCooked()
    {
        yield return MoveTo(cookingPoint, CanCollect);
        if (!arrived) yield break;

        int amount = Mathf.Min(carryCapacity, counter.Missing(ItemType.CookedPatty));

        for (int i = 0; i < amount; i++)
        {
            if (!cookingStation.TryTakeCookedPattyForWorker(out GameObject patty))
                break;

            AddToHand(patty);
        }
    }
}
