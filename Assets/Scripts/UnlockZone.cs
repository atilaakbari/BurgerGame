using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UnlockZone : MonoBehaviour
{
    [Header("شناسه‌ی یکتا")]
    [SerializeField] private string zoneId;

    [Header("پیش‌نیازها")]
    [Tooltip("برای باز شدن این زون، همه‌ی این زون‌ها باید باز شده باشند. خالی یعنی بدون پیش‌نیاز.")]
    [SerializeField] private string[] requiredZoneIds;

    [Header("Cost")]
    [SerializeField] private int totalCost = 500;

    [Header("مدت باز شدن")]
    [SerializeField] private float unlockDuration = 2.5f;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private Image progressFill;

    [Header("چیزهایی که بعد از باز شدن فعال می‌شوند")]
    [SerializeField] private GameObject[] objectsToReveal;

    [Header("چیزهایی که بعد از باز شدن غیرفعال می‌شوند")]
    [SerializeField] private GameObject[] objectsToHide;

    [Header("Effect")]
    [SerializeField] private ParticleSystem unlockEffect;
    [SerializeField] private AudioSource unlockSound;

    [Header("Gem reward")]
    [SerializeField] private int gemReward;

    [SerializeField] private int xp;

    private int remainingCost;
    private float unlockRate;
    private float accumulator;
    private bool playerInside;
    private bool unlocked;
    private bool requirementsAreValid = true;

    public bool HasAllRequirements => HasAllRequiredZones();

    private void Start()
    {
        ValidateRequirements();

        if (SaveManager.Instance != null &&
            SaveManager.Instance.IsZoneUnlocked(zoneId))
        {
            ApplyUnlockedVisuals();
            return;
        }

        remainingCost = SaveManager.Instance != null
            ? SaveManager.Instance.GetZoneRemainingCost(zoneId, totalCost)
            : totalCost;

        unlockRate = unlockDuration > 0f
            ? totalCost / unlockDuration
            : totalCost;

        UpdateUI();
    }

    private void Update()
    {
        if (unlocked || !playerInside || !HasAllRequiredZones())
            return;

        TryDeductMoney();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            playerInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInside = false;
        accumulator = 0f;
    }

    private void ValidateRequirements()
    {
        if (requiredZoneIds == null)
            return;

        foreach (string requiredZoneId in requiredZoneIds)
        {
            if (string.IsNullOrWhiteSpace(requiredZoneId))
            {
                requirementsAreValid = false;
                Debug.LogError(
                    $"UnlockZone '{name}' has an empty prerequisite zone ID.",
                    this
                );
            }
        }
    }

    private bool HasAllRequiredZones()
    {
        if (!requirementsAreValid)
            return false;

        if (requiredZoneIds == null || requiredZoneIds.Length == 0)
            return true;

        if (SaveManager.Instance == null)
            return false;

        foreach (string requiredZoneId in requiredZoneIds)
        {
            if (!SaveManager.Instance.IsZoneUnlocked(requiredZoneId))
                return false;
        }

        return true;
    }

    private void TryDeductMoney()
    {
        if (MoneyManager.Instance == null)
            return;

        accumulator += unlockRate * Time.deltaTime;
        bool spentAnything = false;

        while (accumulator >= 1f && remainingCost > 0)
        {
            if (!MoneyManager.Instance.TrySpend(1))
            {
                accumulator = 0f;
                break;
            }

            remainingCost--;
            accumulator -= 1f;
            spentAnything = true;
        }

        UpdateUI();

        if (remainingCost <= 0)
        {
            Unlock();
        }
        else if (spentAnything && SaveManager.Instance != null)
        {
            SaveManager.Instance.SetZoneProgress(zoneId, remainingCost);
        }
    }

    private void UpdateUI()
    {
        if (costText != null)
            costText.text = remainingCost.ToString();

        if (progressFill != null && totalCost > 0)
            progressFill.fillAmount =
                1f - (float)remainingCost / totalCost;
    }

    private void Unlock()
    {
        if (!HasAllRequiredZones())
            return;

        unlocked = true;
        ApplyUnlockedVisuals();

        if (unlockEffect != null)
            unlockEffect.Play();

        if (unlockSound != null)
            unlockSound.Play();

        if (SaveManager.Instance != null)
            SaveManager.Instance.MarkZoneUnlocked(zoneId);

        if (gemReward > 0 && GemManager.Instance != null)
            GemManager.Instance.AddGems(gemReward);

        if (XPManager.Instance != null)
            XPManager.Instance.AddXP(xp);
    }

    private void ApplyUnlockedVisuals()
    {
        unlocked = true;

        if (objectsToHide != null)
        {
            foreach (GameObject obj in objectsToHide)
            {
                if (obj != null)
                    obj.SetActive(false);
            }
        }

        if (objectsToReveal != null)
        {
            foreach (GameObject obj in objectsToReveal)
            {
                if (obj != null)
                    obj.SetActive(true);
            }
        }
    }
}