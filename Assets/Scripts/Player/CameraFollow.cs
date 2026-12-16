using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Vector3 offset = new Vector3(0f, 8f, -8f);
    [SerializeField] private float smoothSpeed = 5f;

    [Header("وقتی دوربین روی یه نقطه‌ی دیگه (مثلاً زون تازه باز‌شده) متمرکز می‌شه")]
    [SerializeField] private float focusSmoothSpeed = 1.6f;

    private Vector3 velocity;
    private Transform focusOverride; // اگه null نباشه، دوربین به جای پلیر اینو دنبال می‌کنه

    // از بیرون صدا زده می‌شه (UnlockCameraFocus). null = برگرد سمت پلیر
    public void SetFocus(Transform target)
    {
        focusOverride = target;
    }

    private void LateUpdate()
    {
        Transform followed = focusOverride != null ? focusOverride : player;

        if (followed == null)
            return;

        float speed = focusOverride != null ? focusSmoothSpeed : smoothSpeed;

        Vector3 targetPosition = followed.position + offset;
        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref velocity,
            1f / Mathf.Max(speed, 0.01f)
        );
    }
}
