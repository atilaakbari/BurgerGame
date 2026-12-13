using UnityEngine;

[System.Serializable]
public class TableSeat
{
    [Tooltip("جایی که مشتری می‌شینه")]
    public Transform seatPoint;

    [Tooltip("سینی غذای همین صندلی")]
    public Transform trayPoint;

    [HideInInspector] public CustomerAI occupant;

    public bool IsFree => occupant == null;

    public void Clear()
    {
        occupant = null;
    }
}

public class RestaurantTable : MonoBehaviour
{
    [Header("شناسه میز (هرچی کوچیک‌تر، اولویت بالاتر در Sequential)")]
    [SerializeField] private int tableId = 1;

    [Header("Seat ها (هر Seat = یک صندلی + یک Tray)")]
    [SerializeField] private TableSeat[] seats = new TableSeat[1];

    [Header("نقاط کلی میز")]
    [SerializeField] private Transform tablePoint;
    [SerializeField] private Transform waitPosition;

    [Header("پول — مشترک برای همه‌ی صندلی‌های این میز")]
    [SerializeField] private Transform moneyPoint;

    public int TableId => tableId;

    public Transform TablePoint => tablePoint != null ? tablePoint : transform;
    public Transform WaitPosition => waitPosition != null ? waitPosition : TablePoint;
    public Transform MoneyPoint => moneyPoint;

    public int SeatCount => seats != null ? seats.Length : 0;

    public int FreeSeatCount
    {
        get
        {
            if (seats == null) return 0;
            int count = 0;
            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i] != null && seats[i].IsFree)
                    count++;
            }
            return count;
        }
    }

    public bool HasFreeSeat => FreeSeatCount > 0;
    public bool IsFull => !HasFreeSeat;
    public bool IsOccupied => FreeSeatCount < SeatCount;

    // =========================================================
    // ASSIGN / RELEASE
    // =========================================================

    public bool TryAssignSeat(CustomerAI customer, out TableSeat seat)
    {
        seat = null;
        if (customer == null || seats == null)
            return false;

        for (int i = 0; i < seats.Length; i++)
        {
            if (seats[i] != null && seats[i].IsFree)
            {
                seats[i].occupant = customer;
                seat = seats[i];
                return true;
            }
        }
        return false;
    }

    public void ReleaseSeat(CustomerAI customer)
    {
        if (customer == null || seats == null)
            return;

        for (int i = 0; i < seats.Length; i++)
        {
            if (seats[i] != null && seats[i].occupant == customer)
            {
                seats[i].Clear();
                return;
            }
        }
    }

    public void ReleaseTable()
    {
        if (seats == null) return;
        for (int i = 0; i < seats.Length; i++)
        {
            if (seats[i] != null)
                seats[i].Clear();
        }
    }

    // =========================================================
    // HELPERS
    // =========================================================

    public Vector3 GetWaitPosition()
    {
        return WaitPosition.position;
    }

    /// <summary>سینی رو روی TrayPoint همون Seat می‌ذاره</summary>
    public bool PlaceTray(DeliveryTray tray, TableSeat seat)
    {
        if (tray == null)
            return false;

        Transform point = null;

        if (seat != null && seat.trayPoint != null)
            point = seat.trayPoint;

        if (point == null)
        {
            Debug.LogError("RestaurantTable: Tray Point missing for seat on " + gameObject.name);
            return false;
        }

        tray.transform.SetParent(point);
        tray.transform.localPosition = Vector3.zero;
        tray.transform.localRotation = Quaternion.identity;
        return true;
    }

    /// <summary>سازگاری قدیمی</summary>
    public bool PlaceTray(DeliveryTray tray)
    {
        // اگه Seat مشخص نیست، اولین Tray موجود رو استفاده کن
        if (seats != null)
        {
            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i] != null && seats[i].trayPoint != null)
                    return PlaceTray(tray, seats[i]);
            }
        }
        return false;
    }

    public void ClearTray(TableSeat seat)
    {
        if (seat == null || seat.trayPoint == null)
            return;

        for (int i = seat.trayPoint.childCount - 1; i >= 0; i--)
        {
            Transform child = seat.trayPoint.GetChild(i);
            if (child == null) continue;

            DeliveryTray tray = child.GetComponent<DeliveryTray>();
            if (tray != null)
                Destroy(tray.gameObject);
        }
    }

    public void ClearTray()
    {
        if (seats == null) return;
        for (int i = 0; i < seats.Length; i++)
            ClearTray(seats[i]);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (tableId < 1)
            tableId = 1;
    }

    private void OnDrawGizmosSelected()
    {
        if (seats == null) return;

        for (int i = 0; i < seats.Length; i++)
        {
            if (seats[i] == null) continue;

            if (seats[i].seatPoint != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(seats[i].seatPoint.position, 0.15f);
            }

            if (seats[i].trayPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(seats[i].trayPoint.position, Vector3.one * 0.12f);
            }
        }

        if (moneyPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(moneyPoint.position, 0.18f);
        }
    }
#endif
}