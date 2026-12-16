using UnityEngine;

public class LevelUnlocker : MonoBehaviour
{
    [Header("از این لول به بعد باز بشه")]
    [SerializeField] private int requiredLevel = 2;

    [Header("چیزهایی که باید باز بشن")]
    [SerializeField] private GameObject[] objectsToEnable;

    [Header("چیزهایی که باید بسته بشن (اختیاری)")]
    [SerializeField] private GameObject[] objectsToDisable;

    private void OnEnable()
    {
        XPManager.OnLevelUp += OnLevelUp;
        // XPManager بعد از لود سیو این رویداد را صدا می‌زند
        XPManager.OnXPChanged += OnXPChanged;
        // اگه قبلاً لولش رسیده بود هم چک کن
        CheckLevel();
    }

    private void OnDisable()
    {
        XPManager.OnLevelUp -= OnLevelUp;
        XPManager.OnXPChanged -= OnXPChanged;
    }

    private void OnLevelUp(int newLevel)
    {
        CheckLevel();
    }

    private void OnXPChanged(int currentXP, int neededXP, int level)
    {
        CheckLevel();
    }

    // فقط یک بار اعمال می‌شود، وگرنه زونِ خریده‌شده دوباره ظاهر می‌شد
    private bool applied;

    private void CheckLevel()
    {
        if (applied || XPManager.Instance == null) return;

        if (XPManager.Instance.Level >= requiredLevel)
            Apply();
    }

    private void Apply()
    {
        applied = true;

        foreach (var obj in objectsToEnable)
            if (obj != null) obj.SetActive(true);

        foreach (var obj in objectsToDisable)
            if (obj != null) obj.SetActive(false);

        if (TableManager.Instance != null)
            TableManager.Instance.RefreshTables();
    }
}