using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    [Header("تنظیمات")]
    [SerializeField] private float minSecondsBetweenWrites = 0.5f;

    private string SavePath => Path.Combine(Application.persistentDataPath, "save.json");

    public GameSaveData Data { get; private set; }

    private Coroutine pendingSaveRoutine;
    private bool isDirty;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        Load();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
            SaveImmediately();
    }

    private void OnApplicationQuit()
    {
        SaveImmediately();
    }

    // ==========================================================
    // API عمومی
    // ==========================================================

    public void RequestSave()
    {
        isDirty = true;

        if (pendingSaveRoutine == null)
            pendingSaveRoutine = StartCoroutine(DebouncedSaveRoutine());
    }

    private IEnumerator DebouncedSaveRoutine()
    {
        yield return new WaitForSeconds(minSecondsBetweenWrites);

        if (isDirty)
            SaveImmediately();

        pendingSaveRoutine = null;
    }

    public void SaveImmediately()
    {
        isDirty = false;

        if (Data == null)
            Data = new GameSaveData();

        Data.EnsureLists();

        string json = JsonUtility.ToJson(Data, true);
        File.WriteAllText(SavePath, json);

        Debug.Log("Game Saved -> " + SavePath);
    }

    private void Load()
    {
        if (File.Exists(SavePath))
        {
            try
            {
                string json = File.ReadAllText(SavePath);
                Data = JsonUtility.FromJson<GameSaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogError("Save load failed, creating new save. " + e.Message);
                Data = null;
            }
        }

        if (Data == null)
            Data = new GameSaveData();

        Data.EnsureLists();

        

        Debug.Log("Game Loaded <- " + SavePath);
    }

    [ContextMenu("Delete Save (Reset Progress)")]
    public void DeleteSave()
    {
        if (File.Exists(SavePath))
            File.Delete(SavePath);

        Data = new GameSaveData();
        Data.EnsureLists();

        Debug.Log("Save Deleted -> " + SavePath);
    }

    public void DeleteSaveAndReloadScene()
    {
        DeleteSave();
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
        );
    }

    // ==========================================================
    // Station Levels
    // ==========================================================

    public int GetStationLevel(string stationId, int defaultLevel)
    {
        if (Data == null) return defaultLevel;
        Data.EnsureLists();

        foreach (StationSaveEntry entry in Data.stationLevels)
        {
            if (entry != null && entry.id == stationId)
                return entry.level;
        }

        return defaultLevel;
    }

    public void SetStationLevel(string stationId, int level)
    {
        if (Data == null) return;
        Data.EnsureLists();

        foreach (StationSaveEntry entry in Data.stationLevels)
        {
            if (entry != null && entry.id == stationId)
            {
                entry.level = level;
                RequestSave();
                return;
            }
        }

        Data.stationLevels.Add(new StationSaveEntry { id = stationId, level = level });
        RequestSave();
    }

    // ==========================================================
    // Unlock Zones
    // ==========================================================

    private ZoneSaveEntry FindZone(string zoneId)
    {
        if (Data == null) return null;
        Data.EnsureLists();

        foreach (ZoneSaveEntry entry in Data.zones)
        {
            if (entry != null && entry.id == zoneId)
                return entry;
        }

        return null;
    }

    // ==========================================================
    // Tutorial
    // ==========================================================
    public bool IsTutorialDone(string id)
    {
        return Data != null && Data.tutorialsDone != null && Data.tutorialsDone.Contains(id);
    }

    public void MarkTutorialDone(string id)
    {
        if (Data == null) return;
        Data.EnsureLists();

        if (!Data.tutorialsDone.Contains(id))
        {
            Data.tutorialsDone.Add(id);
            RequestSave();
        }
    }

    public bool IsZoneUnlocked(string zoneId)
    {
        ZoneSaveEntry entry = FindZone(zoneId);
        return entry != null && entry.unlocked;
    }

    public int GetZoneRemainingCost(string zoneId, int defaultCost)
    {
        ZoneSaveEntry entry = FindZone(zoneId);

        if (entry != null && !entry.unlocked)
            return entry.remainingCost;

        return defaultCost;
    }

    public void SetZoneProgress(string zoneId, int remainingCost)
    {
        if (Data == null) return;
        Data.EnsureLists();

        ZoneSaveEntry entry = FindZone(zoneId);

        if (entry == null)
        {
            entry = new ZoneSaveEntry { id = zoneId };
            Data.zones.Add(entry);
        }

        entry.unlocked = false;
        entry.remainingCost = remainingCost;

        RequestSave();
    }

    public void MarkZoneUnlocked(string zoneId)
    {
        if (Data == null) return;
        Data.EnsureLists();

        ZoneSaveEntry entry = FindZone(zoneId);

        if (entry == null)
        {
            entry = new ZoneSaveEntry { id = zoneId };
            Data.zones.Add(entry);
        }

        entry.unlocked = true;
        entry.remainingCost = 0;

        RequestSave();
    }

    // ==========================================================
    // Money Piles
    // ==========================================================

    public int GetStationMoneyPile(string stationId)
    {
        if (Data == null) return 0;
        Data.EnsureLists();

        foreach (MoneyPileEntry entry in Data.moneyPiles)
        {
            if (entry != null && entry.stationId == stationId)
                return entry.amount;
        }

        return 0;
    }

    public void SetStationMoneyPile(string stationId, int amount)
    {
        if (Data == null) return;
        Data.EnsureLists();

        amount = Mathf.Max(0, amount);

        foreach (MoneyPileEntry entry in Data.moneyPiles)
        {
            if (entry != null && entry.stationId == stationId)
            {
                entry.amount = amount;
                RequestSave();
                return;
            }
        }

        Data.moneyPiles.Add(new MoneyPileEntry
        {
            stationId = stationId,
            amount = amount
        });

        RequestSave();
    }

    // ==========================================================
    // Achievements
    // ==========================================================
        public int GetTotalBurgersDelivered()
        {
            if (Data == null) return 0;
            return Mathf.Max(0, Data.totalBurgersDelivered);
        }

        public void SetTotalBurgersDelivered(int value)
        {
            if (Data == null) return;
            Data.totalBurgersDelivered = Mathf.Max(0, value);
            RequestSave();
        }

        private AchievementSaveEntry FindAchievement(string id)
        {
            if (Data == null) return null;
            Data.EnsureLists();
            foreach (var e in Data.achievements)
                if (e != null && e.id == id) return e;
            return null;
        }

        public bool IsAchievementUnlocked(string id)
        {
            var e = FindAchievement(id);
            return e != null && e.unlocked;
        }

        public int GetAchievementProgress(string id)
        {
            var e = FindAchievement(id);
            return e != null ? e.progress : 0;
        }

        public void SetAchievementState(string id, bool unlocked, int progress)
        {
            if (Data == null) return;
            Data.EnsureLists();

            var e = FindAchievement(id);
            if (e == null)
            {
                e = new AchievementSaveEntry { id = id };
                Data.achievements.Add(e);
            }
            e.unlocked = unlocked;
            e.progress = Mathf.Max(0, progress);
            RequestSave();
        }

        /*public int GetTotalBurgersDelivered()
        {
            if (Data == null) return 0;
            return Mathf.Max(0, Data.totalBurgersDelivered);
        }

        public void SetTotalBurgersDelivered(int value)
        {
            if (Data == null) return;
            Data.totalBurgersDelivered = Mathf.Max(0, value);
            RequestSave();
        }*/

        public int GetTotalSodasDelivered()
        {
            if (Data == null) return 0;
            return Mathf.Max(0, Data.totalSodasDelivered);
        }

        public void SetTotalSodasDelivered(int value)
        {
            if (Data == null) return;
            Data.totalSodasDelivered = Mathf.Max(0, value);
            RequestSave();
        }

        public int GetTotalMoneyEarned()
        {
            if (Data == null) return 0;
            return Mathf.Max(0, Data.totalMoneyEarned);
        }

        public void SetTotalMoneyEarned(int value)
        {
            if (Data == null) return;
            Data.totalMoneyEarned = Mathf.Max(0, value);
            RequestSave();
        }

        public int GetTotalPattiesCooked()
        {
            if (Data == null) return 0;
            return Mathf.Max(0, Data.totalPattiesCooked);
        }

        public void SetTotalPattiesCooked(int value)
        {
            if (Data == null) return;
            Data.totalPattiesCooked = Mathf.Max(0, value);
            RequestSave();
        }

        public string GetDailyMissionDate()
        {
            if (Data == null) return "";
            return Data.dailyMissionDate ?? "";
        }

        public void SetDailyMissionDate(string date)
        {
            if (Data == null) return;
            Data.dailyMissionDate = date ?? "";
            RequestSave();
        }

        public List<DailyMissionSaveEntry> GetDailyMissions()
        {
            if (Data == null) return new List<DailyMissionSaveEntry>();
            if (Data.dailyMissions == null)
                Data.dailyMissions = new List<DailyMissionSaveEntry>();
            return Data.dailyMissions;
        }

        public void SetDailyMissions(List<DailyMissionSaveEntry> list)
        {
            if (Data == null) return;
            Data.dailyMissions = list ?? new List<DailyMissionSaveEntry>();
            RequestSave();
        }

        public string GetLastLogoutUtc()
        {
            if (Data == null) return "";
            return Data.lastLogoutUtc ?? "";
        }

        public void SetLastLogoutUtc(string utc)
        {
            if (Data == null) return;
            Data.lastLogoutUtc = utc ?? "";
            RequestSave();
        }

        public int GetOfflineProfitLevel()
        {
            if (Data == null) return 1;
            return Mathf.Max(1, Data.offlineProfitLevel);
        }

        public void SetOfflineProfitLevel(int level)
        {
            if (Data == null) return;
            Data.offlineProfitLevel = Mathf.Max(1, level);
            RequestSave();
        }
        // FindAchievement / IsAchievementUnlocked / GetAchievementProgress / SetAchievementState
        // همان قبلی‌ها بمانند

        public string GetLastDailyRewardDate()
        {
            if (Data == null) return "";
            return Data.lastDailyRewardDate ?? "";
        }

        public void SetLastDailyRewardDate(string date)
        {
            if (Data == null) return;
            Data.lastDailyRewardDate = date ?? "";
            RequestSave();
        }

        public int GetDailyRewardDayIndex()
        {
            if (Data == null) return 0;
            return Mathf.Clamp(Data.dailyRewardDayIndex, 0, 6);
        }

        public void SetDailyRewardDayIndex(int index)
        {
            if (Data == null) return;
            Data.dailyRewardDayIndex = Mathf.Clamp(index, 0, 6);
            RequestSave();
        }

        public string GetLastFreeWheelDate()
        {
            if (Data == null) return "";
            return Data.lastFreeWheelDate ?? "";
        }

        public void SetLastFreeWheelDate(string date)
        {
            if (Data == null) return;
            Data.lastFreeWheelDate = date ?? "";
            RequestSave();
        }


        public string GetLastMoneyBoostDate()
        {
            if (Data == null) return "";
            return Data.lastMoneyBoostDate ?? "";
        }

        public void SetLastMoneyBoostDate(string date)
        {
            if (Data == null) return;
            Data.lastMoneyBoostDate = date ?? "";
            RequestSave();
        }

        public string GetLastMoneyPackDate()
        {
            if (Data == null) return "";
            return Data.lastMoneyPackDate ?? "";
        }

        public void SetLastMoneyPackDate(string date)
        {
            if (Data == null) return;
            Data.lastMoneyPackDate = date ?? "";
            RequestSave();
        }
}