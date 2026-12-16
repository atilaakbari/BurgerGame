using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// مدیر آموزش: هر «درس» یه پیام کوتاهه که وقتی شرط شروعش برقرار شد نشون داده می‌شه
// و وقتی شرط تمومش برقرار شد، می‌ره و تو سیو ثبت می‌شه که دیده شده (دیگه تکرار نمی‌شه).
// درس‌ها رو تو Inspector و به ترتیب پر کن؛ آموزش اول بازی و آموزش بخش‌های جدید یکی‌ان.
public class TutorialManager : MonoBehaviour
{
    public enum EndCondition
    {
        Tap,            // لمس پنل
        Seconds,        // بعد از چند ثانیه
        MoneyAtLeast,   // پول به مقدار amount برسه
        ZoneUnlocked,   // زون endZoneId باز بشه
        NearTarget      // پلیر به worldTarget نزدیک بشه (فاصله = amount)
    }

    [Serializable]
    public class Lesson
    {
        [Tooltip("شناسه‌ی یکتا (تو سیو ذخیره می‌شه). مثلاً Intro_1")]
        public string id;
        [TextArea(2, 4)] public string message;

        [Header("شرط شروع (اختیاری - هر دو خالی = بعد از درس قبلی)")]
        [Tooltip("درس وقتی شروع می‌شه که این زون باز شده باشه")]
        public string startAfterZoneId;
        [Tooltip("درس وقتی شروع می‌شه که این درس دیده شده باشه")]
        public string startAfterLessonId;

        [Header("شرط تموم شدن")]
        public EndCondition endCondition = EndCondition.Tap;
        public float amount = 5f;
        public string endZoneId;

        [Header("هدف داخل صحنه (فلش بهش اشاره می‌کنه - اختیاری)")]
        public Transform worldTarget;
    }

    [SerializeField] private List<Lesson> lessons = new List<Lesson>();

    [Header("UI")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI messageText;
    [Tooltip("روی پنل یه Button بذار و اینجا بده تا لمس درس‌های Tap رو رد کنه")]
    [SerializeField] private Button tapButton;

    private Lesson current;
    private float currentStartTime;
    private bool tapped;
    private Transform playerTransform; // کش می‌کنیم تا هر فریم Find نکنیم

    private void Awake()
    {
        if (panel != null)
            panel.SetActive(false);

        if (tapButton != null)
            tapButton.onClick.AddListener(() => tapped = true);
    }

    private void Update()
    {
        if (SaveManager.Instance == null)
            return;

        if (current == null)
        {
            current = FindNextLesson();

            if (current != null)
                ShowLesson(current);

            return;
        }

        if (IsFinished(current))
            FinishLesson();
    }

    private Lesson FindNextLesson()
    {
        foreach (Lesson l in lessons)
        {
            if (string.IsNullOrEmpty(l.id) || SaveManager.Instance.IsTutorialDone(l.id))
                continue;

            if (!string.IsNullOrEmpty(l.startAfterZoneId) && !SaveManager.Instance.IsZoneUnlocked(l.startAfterZoneId))
                continue;

            if (!string.IsNullOrEmpty(l.startAfterLessonId) && !SaveManager.Instance.IsTutorialDone(l.startAfterLessonId))
                continue;

            // اگه شرط شروع نداره، فقط وقتی نوبتشه که همه‌ی درس‌های قبلی خودش (تو لیست) تموم شده باشن
            if (string.IsNullOrEmpty(l.startAfterZoneId) && string.IsNullOrEmpty(l.startAfterLessonId) && !PreviousLessonsDone(l))
                continue;

            return l;
        }

        return null;
    }

    private bool PreviousLessonsDone(Lesson l)
    {
        foreach (Lesson other in lessons)
        {
            if (other == l)
                return true;

            if (!string.IsNullOrEmpty(other.id) && !SaveManager.Instance.IsTutorialDone(other.id))
                return false;
        }

        return true;
    }

    private void ShowLesson(Lesson l)
    {
        currentStartTime = Time.time;
        tapped = false;

        if (messageText != null)
            messageText.text = l.message;

        if (panel != null)
            panel.SetActive(true);

        NextGoalArrow.SetOverrideTarget(l.worldTarget);
    }

    private bool IsFinished(Lesson l)
    {
        switch (l.endCondition)
        {
            case EndCondition.Tap:
                return tapped;

            case EndCondition.Seconds:
                return Time.time - currentStartTime >= l.amount;

            case EndCondition.MoneyAtLeast:
                return MoneyManager.Instance != null && MoneyManager.Instance.Money >= l.amount;

            case EndCondition.ZoneUnlocked:
                return SaveManager.Instance.IsZoneUnlocked(l.endZoneId);

            case EndCondition.NearTarget:
                if (l.worldTarget == null) return true;
                if (playerTransform == null)
                {
                    GameObject p = GameObject.FindGameObjectWithTag("Player");
                    if (p != null) playerTransform = p.transform;
                }
                return playerTransform == null || (playerTransform.position - l.worldTarget.position).magnitude <= l.amount;
        }

        return true;
    }

    private void FinishLesson()
    {
        SaveManager.Instance.MarkTutorialDone(current.id);

        if (panel != null)
            panel.SetActive(false);

        NextGoalArrow.SetOverrideTarget(null);
        current = null;
    }
}
