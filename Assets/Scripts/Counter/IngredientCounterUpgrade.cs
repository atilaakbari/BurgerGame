using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ارتقای ظرفیت کانتر - هم‌الگوی CookingStationUpgrade
public class IngredientCounterUpgrade : MonoBehaviour
{
    [Header("شناسه‌ی یکتا (مثلاً PattyCounter_1)")]
    [SerializeField] private string stationId;

    [SerializeField] private IngredientCounter counter;

    [Header("ظرفیت هر سطح")]
    [SerializeField] private int[] capacityPerLevel = { 2, 3, 4 };

    [Header("Upgrade Cost (ایندکس 0 = از لول 1 به 2)")]
    [SerializeField] private UpgradeCost[] upgradeCosts;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private GameObject upgradeButton;
    [SerializeField] private Image upgradeButtonImage;
    [SerializeField] private Color normalButtonColor = Color.white;
    [SerializeField] private Color notEnoughMoneyColor = Color.red;
    [SerializeField] private float flashDuration = 0.3f;
    [SerializeField] private UpgradeAvailableFX availableIndicator;

    private int currentLevel = 1;
    private bool playerInside;
    private Coroutine flashRoutine;

    private bool CanUpgrade() =>
        currentLevel < capacityPerLevel.Length &&
        upgradeCosts != null && currentLevel - 1 < upgradeCosts.Length;

    private void Start()
    {
        if (SaveManager.Instance != null)
            currentLevel = SaveManager.Instance.GetStationLevel(stationId, 1);

        currentLevel = Mathf.Clamp(currentLevel, 1, capacityPerLevel.Length);
        Apply();
    }

    private void Update()
    {
        bool can = CanUpgrade();

        if (upgradeButton != null)
            upgradeButton.SetActive(playerInside && can);

        if (costText != null)
            costText.text = can ? upgradeCosts[currentLevel - 1].amount.ToString("N0") : "MAX";

        if (availableIndicator != null)
        {
            if (can) availableIndicator.Show();
            else availableIndicator.Hide();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) playerInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) playerInside = false;
    }

    // OnClick دکمه
    public void Upgrade()
    {
        if (!playerInside || !CanUpgrade()) return;

        if (!UpgradePayment.TryPay(upgradeCosts[currentLevel - 1]))
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash());
            return;
        }

        currentLevel++;
        Apply();

        if (SaveManager.Instance != null)
            SaveManager.Instance.SetStationLevel(stationId, currentLevel);
    }

    private void Apply()
    {
        if (counter != null && capacityPerLevel.Length > 0)
            counter.SetCapacity(capacityPerLevel[currentLevel - 1]);
    }

    private IEnumerator Flash()
    {
        if (upgradeButtonImage == null) yield break;

        upgradeButtonImage.color = notEnoughMoneyColor;
        yield return new WaitForSeconds(flashDuration);
        upgradeButtonImage.color = normalButtonColor;
    }
}
