using System.Collections.Generic;
using UnityEngine;

public enum TableAssignMode
{
    Sequential, // اول میز با ID کوچیک‌تر
    Random      // رندوم بین Seatهای خالی
}

public class TableManager : MonoBehaviour
{
    public static TableManager Instance { get; private set; }

    [Header("حالت انتخاب میز")]
    [SerializeField] private TableAssignMode assignMode = TableAssignMode.Sequential;

    private RestaurantTable[] tables;

    private void Awake()
    {
        Instance = this;
        RefreshTables();
    }

    /// <summary>اگه موقع runtime میز جدید باز شد صدا بزن</summary>
    public void RefreshTables()
    {
        tables = FindObjectsByType<RestaurantTable>(FindObjectsSortMode.None);

        // مرتب‌سازی بر اساس TableId (برای Sequential)
        System.Array.Sort(tables, (a, b) =>
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            return a.TableId.CompareTo(b.TableId);
        });
    }

    // =========================================================
    // API اصلی
    // =========================================================

    /// <summary>
    /// یک Seat خالی پیدا می‌کنه و assign می‌کنه.
    /// </summary>
    public bool TryGetFreeSeat(CustomerAI customer, out RestaurantTable table, out TableSeat seat)
    {
        table = null;
        seat = null;

        if (customer == null || tables == null || tables.Length == 0)
            return false;

        if (assignMode == TableAssignMode.Random)
            return TryGetRandomSeat(customer, out table, out seat);

        return TryGetSequentialSeat(customer, out table, out seat);
    }

    private bool TryGetSequentialSeat(CustomerAI customer, out RestaurantTable table, out TableSeat seat)
    {
        table = null;
        seat = null;

        // tables از قبل بر اساس TableId سورت شده
        for (int i = 0; i < tables.Length; i++)
        {
            RestaurantTable t = tables[i];
            if (t == null || !t.HasFreeSeat)
                continue;

            if (t.TryAssignSeat(customer, out seat))
            {
                table = t;
                return true;
            }
        }

        return false;
    }

    private bool TryGetRandomSeat(CustomerAI customer, out RestaurantTable table, out TableSeat seat)
    {
        table = null;
        seat = null;

        List<RestaurantTable> freeTables = new List<RestaurantTable>();

        for (int i = 0; i < tables.Length; i++)
        {
            if (tables[i] != null && tables[i].HasFreeSeat)
                freeTables.Add(tables[i]);
        }

        if (freeTables.Count == 0)
            return false;

        // چند بار تلاش کن تا assign موفق بشه (برای race condition خیلی بعید)
        for (int attempt = 0; attempt < freeTables.Count; attempt++)
        {
            int index = Random.Range(0, freeTables.Count);
            RestaurantTable t = freeTables[index];

            if (t.TryAssignSeat(customer, out seat))
            {
                table = t;
                return true;
            }

            freeTables.RemoveAt(index);
        }

        return false;
    }

    // =========================================================
    // سازگاری با کد قدیمی
    // =========================================================

    public RestaurantTable GetFreeTable()
    {
        if (tables == null) return null;

        for (int i = 0; i < tables.Length; i++)
        {
            if (tables[i] != null && tables[i].HasFreeSeat)
                return tables[i];
        }

        return null;
    }

    public RestaurantTable GetNearestOccupiedTable(Vector3 from)
    {
        if (tables == null) return null;

        RestaurantTable nearest = null;
        float best = float.MaxValue;

        for (int i = 0; i < tables.Length; i++)
        {
            RestaurantTable t = tables[i];
            if (t == null || !t.IsOccupied)
                continue;

            float distance = Vector3.Distance(from, t.transform.position);
            if (distance < best)
            {
                best = distance;
                nearest = t;
            }
        }

        return nearest;
    }

    public int TotalFreeSeats
    {
        get
        {
            if (tables == null) return 0;
            int count = 0;
            for (int i = 0; i < tables.Length; i++)
            {
                if (tables[i] != null)
                    count += tables[i].FreeSeatCount;
            }
            return count;
        }
    }
}