using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class CustomerAI : MonoBehaviour
{
    private NavMeshAgent agent;
    private Animator animator;

    [Header("Animation")]
    [SerializeField] private string isWalkParameter = "IsWalk";
    [SerializeField] private string isCarryParameter = "IsCarry";
    [SerializeField] private string isSitParameter = "IsSit";

    [Header("Order UI")]
    [SerializeField] private GameObject orderUI;
    [SerializeField] private OrderUI orderUIController;

    [Header("Movement")]
    [SerializeField] private float reachDistance = 0.4f;
    [SerializeField] private float seatHeightOffset = 1f;

    [Header("Tray")]
    [SerializeField] private Transform carryPoint;
    [SerializeField] private float trayCarryHeight = 0f;

    [Header("Patience")]
    [SerializeField] private CustomerPatience patience;

    [Header("VIP")]
    [SerializeField] private GameObject vipBadgeRoot;
    [SerializeField] private Transform vipPosCenter;
    [SerializeField] private Transform vipPosAboveOrder;
    [SerializeField] private GameObject vipEffectRoot; // نور / پارتیکل
    [SerializeField] private ParticleSystem vipParticles; // اختیاری

    private Transform exitPoint;

    private QueueManager queueManager;
    private DeliveryStation deliveryStation;

    private RestaurantTable currentTable;
    private TableSeat currentSeat;   // ← اضافه

    private bool goingToSeat;
    private bool waitingForTable;
    private bool usingWorldTarget;

    private Vector3 worldTarget;
    private Transform currentTarget;

    private BurgerOrder currentOrder;

    private float eatingTimer;

    private bool eatingFinished;

    private DeliveryTray servedTray;

    private bool burgerReceived;
    private bool sodaReceived;

    private bool orderCompleted;

    private bool walkState;
    private bool carryState;
    private bool sitState;

    private bool isVIP;
    private float vipMoneyMult = 1f;
    private float vipXpMult = 1f;
    private float vipPatienceBonus = 0f; // ثانیه اضافه

    public bool IsVIP => isVIP;
    public float VipMoneyMultiplier => isVIP ? vipMoneyMult : 1f;
    public float VipXpMultiplier => isVIP ? vipXpMult : 1f;

    // =========================================================
    // PUBLIC PROPERTIES
    // =========================================================

    public BurgerOrder CurrentOrder =>
        currentOrder;

    public bool HasOrder { get; private set; }

    public bool ReachedTarget { get; private set; }

    public bool IsLeaving { get; private set; }

    public bool NeedsBurger
    {
        get
        {
            return currentOrder != null &&
                   !burgerReceived;
        }
    }

    public bool NeedsSoda
    {
        get
        {
            return currentOrder != null &&
                   currentOrder.wantsSoda &&
                   !sodaReceived;
        }
    }

    public bool IsOrderComplete
    {
        get
        {
            if (currentOrder == null)
                return false;

            if (!burgerReceived)
                return false;

            if (
                currentOrder.wantsSoda &&
                !sodaReceived
            )
            {
                return false;
            }

            return true;
        }
    }

    public bool HasBurgerReceived =>
        burgerReceived;

    public bool HasSodaReceived =>
        sodaReceived;

    // =========================================================
    // SETTERS
    // =========================================================

    public void SetExitPoint(
        Transform point
    )
    {
        exitPoint = point;
    }

    public void SetQueueManager(
        QueueManager manager
    )
    {
        queueManager = manager;
    }

    public void SetDeliveryStation(
        DeliveryStation station
    )
    {
        deliveryStation = station;
    }




    // =========================================================
    // AWAKE
    // =========================================================

    private void Awake()
    {
        agent =
            GetComponent<NavMeshAgent>();

        animator =
            GetComponent<Animator>();

        if (agent == null)
        {
            Debug.LogError(
                "NavMeshAgent missing on " +
                gameObject.name
            );
        }

        if (agent != null)
        {
            agent.obstacleAvoidanceType =
                ObstacleAvoidanceType
                    .LowQualityObstacleAvoidance;

            agent.autoBraking = true;
            agent.acceleration = 12f;
        }

        if (animator == null)
        {
            Debug.LogError(
                "Animator missing on " +
                gameObject.name
            );
        }

        HideOrder();
        ClearVIP(); // یا فقط خاموش کردن badge

        SetWalk(false);
        SetCarry(false);
        SetSit(false);
    }

    // =========================================================
    // UPDATE
    // =========================================================

    private void Update()
    {
        CheckArrival();
        UpdateEating();
        TryTakeFreeTable();
        UpdateLocomotionAnimation();

        if (sitState && carryState)
        {
            SetCarry(false);
        }
    }

    // =========================================================
    // MOVE
    // =========================================================

    public void MoveTo(
        Transform target
    )
    {
        if (target == null)
            return;

        if (agent == null)
            return;

        if (!agent.enabled)
            agent.enabled = true;

        usingWorldTarget = false;

        currentTarget = target;

        ReachedTarget = false;

        SetSit(false);

        agent.isStopped = false;
        agent.stoppingDistance = 0f;

        Vector3 direction =
            target.position -
            transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation =
                Quaternion.LookRotation(
                    direction
                );
        }

        agent.SetDestination(
            target.position
        );

        SetWalk(true);
    }

    public void MoveToPosition(
        Vector3 position
    )
    {
        if (agent == null)
            return;

        if (!agent.enabled)
            agent.enabled = true;

        usingWorldTarget = true;

        worldTarget = position;

        currentTarget = null;

        ReachedTarget = false;

        SetSit(false);

        agent.isStopped = false;
        agent.stoppingDistance = 0f;

        Vector3 direction =
            position -
            transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation =
                Quaternion.LookRotation(
                    direction
                );
        }

        agent.SetDestination(
            position
        );

        SetWalk(true);
    }

    // =========================================================
    // ARRIVAL
    // =========================================================

    private void CheckArrival()
    {
        if (agent == null)
            return;

        if (ReachedTarget)
            return;

        if (!agent.enabled)
            return;

        if (
            currentTarget == null &&
            !usingWorldTarget
        )
        {
            return;
        }

        Vector3 from =
            transform.position;

        Vector3 to =
            usingWorldTarget
                ? worldTarget
                : currentTarget.position;

        from.y = 0f;
        to.y = 0f;

        bool closeToTarget =
            Vector3.Distance(
                from,
                to
            ) <= reachDistance;

        bool agentReached = false;

        if (!agent.pathPending)
        {
            if (agent.hasPath)
            {
                agentReached =
                    agent.remainingDistance
                    <= reachDistance;
            }
            else
            {
                agentReached =
                    closeToTarget;
            }
        }

        if (
            agentReached ||
            closeToTarget
        )
        {
            Arrived();
        }
    }

    private void Arrived()
    {
        if (ReachedTarget)
            return;

        ReachedTarget = true;

        if (agent != null && agent.enabled)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        SetWalk(false);

        // رسیدن به TablePoint → حالا برو روی Seat خودش
        if (currentTable != null && !goingToSeat)
        {
            goingToSeat = true;

            Transform seatTarget = null;
            if (currentSeat != null && currentSeat.seatPoint != null)
                seatTarget = currentSeat.seatPoint;

            if (seatTarget != null)
                MoveTo(seatTarget);
            else
                MoveTo(currentTable.TablePoint); // fallback

            return;
        }

        // رسیدن به Seat → بشین و شروع به خوردن
        if (currentTable != null && goingToSeat)
        {
            if (agent != null)
            {
                agent.isStopped = true;
                agent.ResetPath();
                agent.enabled = false;
            }

            Transform seat = currentSeat != null ? currentSeat.seatPoint : null;

            if (seat != null)
            {
                transform.position = seat.position;
                transform.rotation = seat.rotation;
            }

            BeginEating();
            return;
        }

        if (IsLeaving)
        {
            Destroy(gameObject);
            return;
        }

        PlayStandingIdle();

        currentTarget = null;
        usingWorldTarget = false;
    }

    // =========================================================
    // ANIMATION
    // =========================================================

    private void PlayStandingIdle()
    {
        SetSit(false);

        SetWalk(false);

        SetCarry(
            HasAnyReceivedFood()
        );
    }

    private bool HasAnyReceivedFood()
    {
        // فقط وقتی واقعاً Tray دست مشتری است،
        // انیمیشن Carry فعال باشد.
        return servedTray != null;
    }

    private void UpdateLocomotionAnimation()
    {
        if (sitState)
            return;

        if (
            agent == null ||
            !agent.enabled
        )
        {
            PlayStandingIdle();
            return;
        }

        bool moving =
            !agent.isStopped &&
            (
                agent.velocity.sqrMagnitude >
                0.05f ||

                (
                    agent.hasPath &&
                    agent.remainingDistance >
                    reachDistance
                )
            );

        if (moving)
        {
            SetSit(false);

            SetWalk(true);

            SetCarry(
                HasAnyReceivedFood()
            );

            return;
        }

        PlayStandingIdle();
    }

    private void SetWalk(
        bool value
    )
    {
        if (
            animator == null ||
            walkState == value
        )
        {
            return;
        }

        walkState = value;

        animator.SetBool(
            isWalkParameter,
            value
        );
    }

    public void SetCarry(bool value)
    {
        carryState = value;

        if (animator == null)
            return;

        // همیشه مقدار Animator را تنظیم کن
        // حتی اگر مقدار داخلی قبلاً همان بوده باشد.
        animator.SetBool(
            isCarryParameter,
            value
        );
    }

    public bool IsCarrying()
    {
        return carryState;
    }

    public void SetSit(
        bool value
    )
    {
        if (animator == null)
            return;

        if (sitState != value)
        {
            sitState = value;

            animator.SetBool(
                isSitParameter,
                value
            );
        }

        if (value)
        {
            SetWalk(false);

            if (agent != null)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }
    }

    public bool IsSitting()
    {
        return sitState;
    }

    // =========================================================
    // ORDER
    // =========================================================

    public void SetOrder(
        BurgerOrder order
    )
    {
        currentOrder = order;

        HasOrder =
            order != null;

        burgerReceived = false;
        sodaReceived = false;

        orderCompleted = false;

        servedTray = null;

        eatingFinished = false;

        if (order != null)
        {
            Debug.Log(
                gameObject.name +
                " Order: " +
                order.name +
                " | Soda: " +
                order.wantsSoda
            );

            if (
                orderUIController != null
            )
            {
                orderUIController.ShowOrder(
                    order
                );
            }

            ShowOrder();
        }
        else
        {
            HideOrder();
        }
    }

    public void ReceiveOrder()
    {
        HasOrder = true;
    }

    // =========================================================
    // ORDER UI
    // =========================================================

    public void ShowOrder()
    {
        // تا سفارش مشخص نشده، تایمر صبر را شروع نکن
        // (وگرنه زمان پیش‌فرض ۶۰ ثانیه جای patienceTime سفارش می‌ماند)
        if (currentOrder == null)
            return;

        if (orderUI != null)
            orderUI.SetActive(true);

        if (patience != null)
        {
            float wait = 60f;
            if (currentOrder != null && currentOrder.patienceTime > 0.01f)
                wait = currentOrder.patienceTime;

            if (isVIP)
                wait += vipPatienceBonus;

            patience.StartPatience(wait);
        }

        PlaceVipBadge(true);
    }

    public void HideOrder()
    {
        if (orderUIController != null)
            orderUIController.ClearUI();

        if (orderUI != null)
            orderUI.SetActive(false);

        if (patience != null)
            patience.StopPatience();

        // مثل اوردر: بج و مه VIP خاموش
        if (vipBadgeRoot != null)
            vipBadgeRoot.SetActive(false);

        StopVipEffect();
    }
    

    // =========================================================
    // RECEIVE TRAY
    // =========================================================

        public bool ReceiveTray(DeliveryTray tray)
    {
        if (tray == null || currentOrder == null)
            return false;

        if (carryPoint == null)
        {
            Debug.LogError("CustomerAI: CarryPoint missing!");
            return false;
        }

        // بدون برگر تحویل نگیر
        if (!tray.ContainsBurger())
            return false;

        // اگر سودا لازم است، باید روی سینی باشد
        if (currentOrder.wantsSoda && !tray.ContainsSoda())
            return false;

        servedTray = tray;
        tray.transform.SetParent(carryPoint, false);
        tray.transform.localPosition = Vector3.up * trayCarryHeight;
        tray.transform.localRotation = Quaternion.identity;

        burgerReceived = true;
        sodaReceived = !currentOrder.wantsSoda || tray.ContainsSoda();

        SetCarry(true);
        TryStartAfterOrderComplete();
        return true;
    }

    // =========================================================
    // ORDER COMPLETE
    // =========================================================

    private void TryStartAfterOrderComplete()
    {
        if (!IsOrderComplete)
            return;

        if (orderCompleted)
            return;

        orderCompleted = true;

        HideOrder();

        if (queueManager != null)
        {
            if (exitPoint == null)
            {
                exitPoint =
                    queueManager.ExitPoint;
            }

            queueManager.RemoveCustomer(
                this
            );
        }

        if (!TryGoToTable())
        {
            WaitNearSeatedCustomer();
        }
    }

    // =========================================================
    // TABLE
    // =========================================================

    private bool TryGoToTable()
    {
        if (TableManager.Instance == null)
            return false;

        // Seat خالی رو از TableManager بگیر (Sequential / Random)
        if (!TableManager.Instance.TryGetFreeSeat(
                this,
                out RestaurantTable freeTable,
                out TableSeat freeSeat))
        {
            return false;
        }

        waitingForTable = false;
        currentTable = freeTable;
        currentSeat = freeSeat;
        goingToSeat = false;

        MoveTo(currentTable.TablePoint);
        return true;
    }

    private void WaitNearSeatedCustomer()
    {
        waitingForTable = true;

        currentTable = null;
        currentSeat = null;
        goingToSeat = false;

        RestaurantTable busyTable = null;

        if (TableManager.Instance != null)
        {
            busyTable = TableManager.Instance.GetNearestOccupiedTable(
                transform.position
            );
        }

        if (busyTable != null)
        {
            MoveToPosition(busyTable.GetWaitPosition());
        }
        else
        {
            StopMoving();
        }
    }

    private void TryTakeFreeTable()
    {
        if (!waitingForTable)
            return;

        if (IsLeaving)
            return;

        if (IsSitting())
            return;

        if (!IsOrderComplete)
            return;

        TryGoToTable();
    }

    // =========================================================
    // EATING
    // =========================================================

    private void BeginEating()
    {
        if (!IsOrderComplete)
            return;

        waitingForTable = false;

        // سینی را روی میز قرار بده
        PlaceTrayOnTable();

        // اول Sit
        SetSit(true);

        // بعد Carry حتماً خاموش شود
        SetCarry(false);

        if (currentOrder != null)
        {
            eatingTimer =
                currentOrder.eatingTime;
        }

        eatingFinished = false;
    }

    private void PlaceTrayOnTable()
    {
        if (servedTray == null)
            return;

        if (currentTable == null)
            return;

        // سینی روی TrayPoint همون Seat
        currentTable.PlaceTray(servedTray, currentSeat);
    }

    private void UpdateEating()
    {
        if (!IsSitting())
            return;

        if (currentTable == null)
            return;

        if (currentOrder == null)
            return;

        if (eatingFinished)
            return;

        eatingTimer -=
            Time.deltaTime;

        if (eatingTimer <= 0f)
        {
            eatingFinished = true;

            FinishEating();
        }
    }

    private void FinishEating()
    {
        if (currentTable == null)
            return;

        Debug.Log(gameObject.name + " finished eating!");

        ClearFoodFromTable();

        burgerReceived = false;
        sodaReceived = false;

        // پول روی MoneyPoint مشترک میز
        if (deliveryStation != null)
        {
            deliveryStation.SpawnEatingMoney(
                this,
                currentTable
            );
        }

        // فقط Seat خود این مشتری آزاد بشه (نه کل میز)
        currentTable.ReleaseSeat(this);

        currentTable = null;
        currentSeat = null;
        waitingForTable = false;

        if (queueManager != null)
        {
            queueManager.RemoveCustomer(this);
        }

        StartCoroutine(StandUpAndLeave());
    }

    // =========================================================
    // CLEAR TRAY
    // =========================================================

    private void ClearFoodFromTable()
    {
        if (servedTray == null)
            return;

        Destroy(
            servedTray.gameObject
        );

        servedTray = null;
    }

    // =========================================================
    // LEAVE
    // =========================================================

    private IEnumerator StandUpAndLeave()
    {
        SetSit(false);
        SetCarry(false);

        yield return null;

        SetWalk(true);

        yield return new WaitForSeconds(
            0.15f
        );

        StartLeaving();
    }

    public void Leave()
    {
        StartLeaving();
    }

    public void Leave(
        Transform point
    )
    {
        if (point != null)
            exitPoint = point;

        StartLeaving();
    }

    private void StartLeaving()
    {
        if (
            IsLeaving &&
            currentTarget == exitPoint &&
            exitPoint != null
        )
        {
            return;
        }

        IsLeaving = true;

        goingToSeat = false;
        waitingForTable = false;

        // اگر هنوز Seat داشت، آزادش کن
        if (currentTable != null)
        {
            currentTable.ReleaseSeat(this);
            currentTable = null;
            currentSeat = null;
        }

        SetSit(false);
        SetCarry(false);
        SetWalk(true);

        PlaceAgentOnNavMesh();

        if (exitPoint == null && queueManager != null)
        {
            exitPoint = queueManager.ExitPoint;
        }

        if (exitPoint == null)
        {
            Debug.LogError(
                "Exit Point is not assigned on " +
                gameObject.name
            );

            Destroy(gameObject);
            return;
        }

        MoveTo(exitPoint);
    }

    private void PlaceAgentOnNavMesh()
    {
        if (agent == null)
            return;

        if (!agent.enabled)
            agent.enabled = true;

        Vector3 sampleOrigin =
            transform.position;

        if (
            NavMesh.SamplePosition(
                sampleOrigin,
                out NavMeshHit hit,
                2f,
                NavMesh.AllAreas
            )
        )
        {
            agent.Warp(
                hit.position
            );
        }
    }

    // =========================================================
    // STOP
    // =========================================================

    public void StopMoving()
    {
        if (agent != null)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        currentTarget = null;

        ReachedTarget = true;

        PlayStandingIdle();
    }

    public float FinishPatienceAndGetPayMultiplier()
    {
        if (patience == null)
            return 1f;

        return patience.FinishAndGetMultiplier();
    }

    public void SetAsVIP(float moneyMult, float xpMult, float patienceBonusSeconds)
    {
        isVIP = true;
        vipMoneyMult = moneyMult;
        vipXpMult = xpMult;
        vipPatienceBonus = patienceBonusSeconds;

        // لباس مخصوص VIP
        CustomerAppearance appearance = GetComponent<CustomerAppearance>();
        if (appearance != null)
            appearance.ApplyVipOutfit();

        if (vipBadgeRoot != null)
            vipBadgeRoot.SetActive(true);

        PlaceVipBadge(false);
        PlayVipEffect();
    }

    public void ClearVIP()
    {
        isVIP = false;
        vipMoneyMult = 1f;
        vipXpMult = 1f;
        vipPatienceBonus = 0f;

        if (vipBadgeRoot != null)
            vipBadgeRoot.SetActive(false);

        StopVipEffect();
    }

    private Coroutine vipPlayRoutine;

    private void PlayVipEffect()
    {
        if (vipPlayRoutine != null)
            StopCoroutine(vipPlayRoutine);

        vipPlayRoutine = StartCoroutine(PlayVipEffectNextFrame());
    }

    private IEnumerator PlayVipEffectNextFrame()
    {
        if (vipEffectRoot != null)
            vipEffectRoot.SetActive(true);

        if (vipParticles == null)
        {
            Debug.LogWarning("[VIP] vipParticles is NULL");
            yield break;
        }

        if (!vipParticles.gameObject.activeSelf)
            vipParticles.gameObject.SetActive(true);

        // یک فریم صبر کن تا Active کامل شود
        yield return null;

        vipParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        vipParticles.Play(true);

        Debug.Log("[VIP] Particles Play after activate");
        vipPlayRoutine = null;
    }

    private void StopVipEffect()
    {
        if (vipPlayRoutine != null)
        {
            StopCoroutine(vipPlayRoutine);
            vipPlayRoutine = null;
        }

        if (vipParticles != null)
            vipParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (vipEffectRoot != null)
            vipEffectRoot.SetActive(false);
    }
    private void PlaceVipBadge(bool orderVisible)
    {
        if (!isVIP || vipBadgeRoot == null)
            return;

        Transform target = orderVisible ? vipPosAboveOrder : vipPosCenter;
        if (target == null)
            return;

        vipBadgeRoot.transform.position = target.position;
        vipBadgeRoot.transform.rotation = target.rotation;
    }


}