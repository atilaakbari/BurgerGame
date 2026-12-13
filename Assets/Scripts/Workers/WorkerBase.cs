using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// پایه‌ی مشترک همه‌ی کارگرها: حرکت، حمل، انیمیشن و حلقه‌ی تصمیم‌گیری
// هر دور فقط «یک کار» انجام می‌شود و بعد وضعیت دوباره سنجیده می‌شود
public abstract class WorkerBase : MonoBehaviour
{
    [Header("References")]
    [SerializeField] protected NavMeshAgent agent;
    [SerializeField] protected Animator animator;

    [Header("Animation")]
    [SerializeField] protected string isWalkParameter = "IsWalk";
    [SerializeField] protected string isCarryParameter = "IsCarry";

    [Header("Carry / Speed")]
    [Min(1)]
    [SerializeField] protected int carryCapacity = 1;
    [SerializeField] protected float moveSpeed = 2.5f;
    [SerializeField] protected float stoppingDistance = 0.35f;

    [Header("Carry Visual")]
    [SerializeField] protected Transform carryPoint;
    [SerializeField] protected float carryHeightStart = 0.8f;
    [SerializeField] protected float carryHeightStep = 0.15f;

    [Header("Settings")]
    [SerializeField] protected float checkInterval = 0.25f;
    [Tooltip("اگر این‌قدر ثانیه در مسیر تکان نخورد، از اول تصمیم می‌گیرد")]
    [SerializeField] protected float stuckTimeout = 3f;

    protected readonly List<GameObject> carried = new List<GameObject>();
    protected bool arrived;   // نتیجه‌ی آخرین MoveTo

    private Coroutine loop;

    public int CarryCapacity => carryCapacity;
    public float MoveSpeed => moveSpeed;

    protected virtual void Awake()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.stoppingDistance = stoppingDistance;
            agent.autoBraking = true;
        }

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.stoppingDistance = stoppingDistance;
            agent.autoBraking = true;

            // کارگرها از میان هم رد شوند تا روبه‌روی هم گیر نکنند
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }
    }

    // OnEnable تا اگر کارگر بعداً با UnlockZone فعال شد هم شروع به کار کند
    protected virtual void OnEnable() => StartWorker();

    protected virtual void OnDisable() => StopWorker();

    public void StartWorker()
    {
        StopWorker();
        loop = StartCoroutine(WorkerLoop());
    }

    public void StopWorker()
    {
        if (loop != null)
        {
            StopCoroutine(loop);
            loop = null;
        }

        StopAgent();
        SetWalk(false);
    }

    private IEnumerator WorkerLoop()
    {
        yield return null; // یک فریم صبر تا همه‌ی Startها اجرا شوند

        while (true)
        {
            if (agent != null && RefsOk())
                yield return Tick();

            UpdateCarryAnim();
            yield return new WaitForSeconds(checkInterval);
        }
    }

    protected abstract bool RefsOk();
    protected abstract IEnumerator Tick();

    // =========================================================
    // حرکت (قابل لغو)
    // =========================================================
    protected IEnumerator MoveTo(Transform target, Func<bool> stillNeeded = null)
    {
        arrived = false;

        if (target == null || agent == null)
            yield break;

        if (!agent.enabled) agent.enabled = true;
        if (!agent.isOnNavMesh) yield break;

        // اگر همین الان در مقصد است، راه نرو (تا انیمیشن پرش نکند)
        Vector3 offset = target.position - transform.position;
        offset.y = 0f;

        if (offset.magnitude <= stoppingDistance + 0.05f)
        {
            arrived = true;
            yield break;
        }

        agent.isStopped = false;
        agent.speed = moveSpeed;
        agent.stoppingDistance = stoppingDistance;
        agent.SetDestination(target.position);

        SetWalk(true);
        UpdateCarryAnim();

        float stuckTimer = 0f;

        while (true)
        {
            // مثلاً پلیر زودتر کار را انجام داده → همان وسط راه رها کن
            if (stillNeeded != null && !stillNeeded())
                break;

            if (!agent.pathPending)
            {
                if (agent.pathStatus == NavMeshPathStatus.PathInvalid)
                    break;

                if (agent.remainingDistance <= agent.stoppingDistance + 0.05f)
                {
                    arrived = true;
                    break;
                }

                stuckTimer = agent.velocity.sqrMagnitude < 0.01f
                    ? stuckTimer + Time.deltaTime
                    : 0f;

                if (stuckTimer >= stuckTimeout)
                    break;
            }

            yield return null;
        }

        StopAgent();
        SetWalk(false);
    }

    protected void StopAgent()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;

        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
    }

    // =========================================================
    // دست کارگر
    // =========================================================
    protected static ItemType TypeOf(GameObject item)
    {
        if (item == null) return ItemType.None;
        Item data = item.GetComponent<Item>();
        return data != null ? data.Type : ItemType.None;
    }

    protected void AddToHand(GameObject item)
    {
        if (item == null) return;

        carried.Add(item);
        AttachToHand(item, carried.Count - 1);
        UpdateCarryAnim();
    }

    protected void AttachToHand(GameObject item, int index)
    {
        Transform parent = carryPoint != null ? carryPoint : transform;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = Vector3.up * (carryHeightStart + index * carryHeightStep);
        item.transform.localRotation = Quaternion.identity;

        Rigidbody rb = item.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        Collider col = item.GetComponent<Collider>();
        if (col != null) col.enabled = false;
    }

    // با false جدا می‌کنیم تا Scale اصلی آیتم حفظ شود
    protected static void Detach(GameObject item)
    {
        if (item != null)
            item.transform.SetParent(null, false);
    }

    // آیتم‌هایی که این کانتر قبول می‌کند را می‌چیند (حتی اگر پر باشد → +1)
    protected IEnumerator DepositTo(IngredientCounter counter, Transform point)
    {
        yield return MoveTo(point);
        if (!arrived) yield break;

        for (int i = carried.Count - 1; i >= 0; i--)
        {
            GameObject item = carried[i];

            if (item == null)
            {
                carried.RemoveAt(i);
                continue;
            }

            if (!counter.Accepts(TypeOf(item)))
                continue;

            carried.RemoveAt(i);
            Detach(item);
            counter.Add(item);
        }

        UpdateCarryAnim();
    }

    protected void DestroyHand()
    {
        foreach (GameObject item in carried)
            if (item != null) Destroy(item);

        carried.Clear();
        UpdateCarryAnim();
    }

    // =========================================================
    // انیمیشن
    // =========================================================
    protected virtual bool IsCarryingSomething => carried.Count > 0;

    protected void UpdateCarryAnim()
    {
        if (animator != null)
            animator.SetBool(isCarryParameter, IsCarryingSomething);
    }

    protected void SetWalk(bool value)
    {
        if (animator != null)
            animator.SetBool(isWalkParameter, value);
    }

    // =========================================================
    // ارتقا (همان متدهای قبلی)
    // =========================================================
    public void UpgradeCapacity(int newCapacity)
    {
        carryCapacity = Mathf.Max(1, newCapacity);
    }

    public void UpgradeSpeed(float newSpeed)
    {
        if (newSpeed <= 0f) return;

        moveSpeed = newSpeed;
        if (agent != null) agent.speed = moveSpeed;
    }
}
