using System.Collections;
using UnityEngine;

// این اسکریپت رو روی یه GameObject خالی تو صحنه بذار (مثلاً کنار GameManager).
// هر وقت بازیکن یه UnlockZone رو کامل باز کنه، دوربین نرم میره روی چیزی که باز شده،
// چند ثانیه نگه می‌داره و بعد برمی‌گرده سمت پلیر.
public class UnlockCameraFocus : MonoBehaviour
{
    [SerializeField] private CameraFollow cameraFollow;

    [Header("زمان‌بندی (ثانیه)")]
    [Tooltip("صبر قبل از شروع حرکت دوربین (که افکت باز شدن دیده بشه)")]
    [SerializeField] private float delayBefore = 0.6f;
    [Tooltip("چقدر دوربین روی مکان جدید بمونه")]
    [SerializeField] private float holdTime = 2.2f;

    private Transform focusPoint;
    private Coroutine routine;

    private void Awake()
    {
        // یه نقطه‌ی خالی که دوربین به جای پلیر دنبالش می‌کنه
        focusPoint = new GameObject("CameraFocusPoint").transform;
        focusPoint.SetParent(transform);
    }

    private void OnEnable()
    {
        UnlockZone.OnZoneUnlocked += HandleZoneUnlocked;
    }

    private void OnDisable()
    {
        UnlockZone.OnZoneUnlocked -= HandleZoneUnlocked;

        if (cameraFollow != null)
            cameraFollow.SetFocus(null);
    }

    private void HandleZoneUnlocked(UnlockZone zone)
    {
        if (cameraFollow == null || zone == null)
            return;

        // اگه زون قبلی هنوز داره نشون داده می‌شه، با این یکی عوضش کن
        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(FocusRoutine(zone));
    }

    private IEnumerator FocusRoutine(UnlockZone zone)
    {
        yield return new WaitForSeconds(delayBefore);

        focusPoint.position = zone.GetFocusPosition();
        cameraFollow.SetFocus(focusPoint);

        yield return new WaitForSeconds(holdTime);

        cameraFollow.SetFocus(null);
        routine = null;
    }
}
