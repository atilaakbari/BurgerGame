using UnityEngine;

// فلش هدف بعدی: بالای سر پلیر می‌چرخه و به نزدیک‌ترین/ارزون‌ترین UnlockZone فعال اشاره می‌کنه.
// ساختار: یه GameObject خالی (این اسکریپت روشه) + یه بچه به اسم Visual که مدل/اسپرایت فلشه
// (می‌تونی از پریفب Arrow پروژه استفاده کنی). فلش باید به سمت +Z مدل نگاه کنه.
public class NextGoalArrow : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private GameObject visual;

    [Header("ظاهر")]
    [SerializeField] private float height = 2.4f;
    [SerializeField] private float bobAmplitude = 0.15f;
    [SerializeField] private float bobSpeed = 4f;
    [Tooltip("وقتی پلیر نزدیک هدف شد فلش مخفی می‌شه")]
    [SerializeField] private float hideDistance = 3.5f;

    // آموزش می‌تونه موقتاً هدف فلش رو عوض کنه (null = حالت عادی)
    private static Transform overrideTarget;
    public static void SetOverrideTarget(Transform t) { overrideTarget = t; }

    private UnlockZone cachedZone;
    private float nextPickTime;

    private void Update()
    {
        if (player == null || visual == null)
            return;

        Vector3 targetPos;

        if (!TryGetTarget(out targetPos))
        {
            if (visual.activeSelf) visual.SetActive(false);
            return;
        }

        Vector3 from = player.position;
        Vector3 flat = targetPos - from;
        flat.y = 0f;

        if (flat.magnitude < hideDistance)
        {
            if (visual.activeSelf) visual.SetActive(false);
            return;
        }

        if (!visual.activeSelf) visual.SetActive(true);

        float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.position = from + Vector3.up * (height + bob);
        transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }

    private bool TryGetTarget(out Vector3 pos)
    {
        if (overrideTarget != null)
        {
            pos = overrideTarget.position;
            return true;
        }

        // هر نیم ثانیه یه بار دوباره انتخاب کن (ارزون‌تر = هدف نزدیک‌تر تو مسیر پیشرفت)
        if (Time.time >= nextPickTime || cachedZone == null || cachedZone.IsUnlocked || !cachedZone.gameObject.activeInHierarchy)
        {
            nextPickTime = Time.time + 0.5f;
            cachedZone = PickBestZone();
        }

        if (cachedZone == null)
        {
            pos = Vector3.zero;
            return false;
        }

        pos = cachedZone.transform.position;
        return true;
    }

    private UnlockZone PickBestZone()
    {
        UnlockZone best = null;

        foreach (UnlockZone z in UnlockZone.LockedZones)
        {
            if (z == null || z.IsUnlocked || !z.gameObject.activeInHierarchy)
                continue;

            if (best == null
                || z.TotalCost < best.TotalCost
                || (z.TotalCost == best.TotalCost &&
                    (z.transform.position - player.position).sqrMagnitude <
                    (best.transform.position - player.position).sqrMagnitude))
            {
                best = z;
            }
        }

        return best;
    }
}
