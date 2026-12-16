#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// ابزار ساخت زون‌های پیشرفت. منوی: Burger > Progression
// 1) Create Unlock Zones: همه‌ی UnlockZone ها رو با zoneId/قیمت/جم/XP و زنجیره می‌سازه.
//    بعدش فقط باید هر کدوم رو با درگ بذاری جای خودش و دیوار/میز/دستگاه مربوطه رو
//    به Objects To Reveal اضافه کنی.
// 2) Create Tutorial UI: پنل آموزش + TutorialManager با درس‌های پیش‌فرض (متن‌ها رو عوض کن).
public static class ProgressionSetupTool
{
    private const string ZonePrefabPath = "Assets/Prefabs/UnlockZone_NewStation.prefab";

    private class Row
    {
        public string id; public int cost; public int gems; public string prereq;
        public Row(string id, int cost, int gems, string prereq)
        { this.id = id; this.cost = cost; this.gems = gems; this.prereq = prereq; }
    }

    // ترتیب = ترتیب خرید تو بازی. prereq خالی = از اول فعاله.
    // XP = cost / 40 (حداقل ۵). Zone_SodaStation همون id قدیمی‌ته (ماموریت‌های روزانه ازش استفاده می‌کنن).
    private static readonly Row[] Plan =
    {
        new Row("Zone_Hall_T3",            40,   0, ""),
        new Row("Zone_Hall_T4",            70,   0, "Zone_Hall_T3"),
        new Row("Zone_Hall_T5_6",          180,  0, "Zone_Hall_T4"),
        new Row("Zone_CuttingStation",     260,  0, ""),
        new Row("Zone_Cheese",             320,  0, "Zone_CuttingStation"),
        new Row("Zone_Hall_T7_8",          380,  0, "Zone_Hall_T5_6"),
        new Row("Zone_Lettuce",            600,  0, "Zone_Cheese"),
        new Row("Zone_Tomato",             800,  1, "Zone_Lettuce"),
        new Row("Zone_SodaStation",        1300, 2, "Zone_Tomato"),
        new Row("Zone_Counter4Slot",       1350, 0, "Zone_SodaStation"),
        new Row("Zone_CookWorker",         1950, 1, "Zone_Counter4Slot"),
        new Row("Zone_RoundRoom",          2100, 3, "Zone_CookWorker"),
        new Row("Zone_RoundRoom_TablesA",  1350, 0, "Zone_RoundRoom"),
        new Row("Zone_CutWorker",          3150, 1, "Zone_CookWorker"),
        new Row("Zone_AssembleWorker",     4650, 2, "Zone_CutWorker"),
        new Row("Zone_RoundRoom_TablesB",  1700, 0, "Zone_RoundRoom"),
        new Row("Zone_BoothRoom",          3750, 3, "Zone_RoundRoom"),
        new Row("Zone_BoothRoom_TablesA",  1100, 0, "Zone_BoothRoom"),
        new Row("Zone_BoothRoom_TablesB",  1400, 0, "Zone_BoothRoom"),
        new Row("Zone_RightRoom1",         4250, 4, "Zone_BoothRoom"),
        new Row("Zone_RightRoom1_TablesA", 2100, 0, "Zone_RightRoom1"),
        new Row("Zone_RightRoom1_TablesB", 2600, 0, "Zone_RightRoom1"),
        new Row("Zone_DecorRoom1",         5500, 3, "Zone_BoothRoom"),
        new Row("Zone_RightRoom2",         5800, 4, "Zone_DecorRoom1"),
        new Row("Zone_RightRoom2_TablesA", 3550, 0, "Zone_RightRoom2"),
        new Row("Zone_RightRoom2_TablesB", 4400, 0, "Zone_RightRoom2"),
        new Row("Zone_DecorRoom2",         6000, 4, "Zone_DecorRoom1"),
        new Row("Zone_DecorRoom3",         8500, 5, "Zone_DecorRoom2"),
    };

    [MenuItem("Burger/Progression/Create Unlock Zones")]
    public static void CreateZones()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZonePrefabPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("خطا", "پریفب پیدا نشد: " + ZonePrefabPath, "باشه");
            return;
        }

        // زون‌هایی که از قبل تو صحنه هستن (حتی غیرفعال‌ها)
        var existing = new Dictionary<string, UnlockZone>();
        foreach (UnlockZone z in Object.FindObjectsByType<UnlockZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string zid = new SerializedObject(z).FindProperty("zoneId").stringValue;
            if (!string.IsNullOrEmpty(zid)) existing[zid] = z;
        }

        GameObject root = GameObject.Find("UnlockZones");
        if (root == null) root = new GameObject("UnlockZones");

        int created = 0;
        var byId = new Dictionary<string, UnlockZone>();

        for (int i = 0; i < Plan.Length; i++)
        {
            Row r = Plan[i];
            UnlockZone zone;

            if (existing.TryGetValue(r.id, out zone))
            {
                // از قبل هست: موقعیت و ارجاع‌هاش رو دست نمی‌زنیم، فقط عددها
            }
            else
            {
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.name = "UZ_" + r.id;
                // ردیف موقت کنار هم تا گم نشن؛ خودت جاشون رو عوض کن
                go.transform.position = new Vector3(-20f + (i % 14) * 3f, 0.05f, -20f - (i / 14) * 3f);
                zone = go.GetComponent<UnlockZone>();
                created++;
                Undo.RegisterCreatedObjectUndo(go, "Create Unlock Zone");
            }

            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("zoneId").stringValue = r.id;
            so.FindProperty("totalCost").intValue = r.cost;
            so.FindProperty("gemReward").intValue = r.gems;
            so.FindProperty("xp").intValue = Mathf.Max(5, r.cost / 40);
            so.ApplyModifiedProperties();
            byId[r.id] = zone;
        }

        // زنجیره: زون وابسته از اول غیرفعاله و با باز شدن پیش‌نیازش روشن می‌شه
        foreach (Row r in Plan)
        {
            if (string.IsNullOrEmpty(r.prereq)) continue;

            UnlockZone dep = byId[r.id];
            UnlockZone pre = byId[r.prereq];

            dep.gameObject.SetActive(false);

            SerializedObject so = new SerializedObject(pre);
            SerializedProperty list = so.FindProperty("objectsToReveal");

            bool has = false;
            for (int k = 0; k < list.arraySize; k++)
                if (list.GetArrayElementAtIndex(k).objectReferenceValue == dep.gameObject) has = true;

            if (!has)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = dep.gameObject;
                so.ApplyModifiedProperties();
            }
        }

        EditorUtility.SetDirty(root);
        UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();

        Debug.Log("[Progression] ساخته شد: " + created + " زون جدید، " + (Plan.Length - created) + " زون از قبل بود. ردیف موقتشون زیر UnlockZones هست.");
        Selection.activeGameObject = root;
    }

    [MenuItem("Burger/Progression/Create Tutorial UI")]
    public static void CreateTutorialUI()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("خطا", "تو صحنه Canvas پیدا نشد.", "باشه");
            return;
        }

        // پنل: بالای صفحه، وسط
        GameObject panel = new GameObject("TutorialPanel", typeof(RectTransform), typeof(Image), typeof(Button));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.5f, 1f);
        prt.anchorMax = new Vector2(0.5f, 1f);
        prt.pivot = new Vector2(0.5f, 1f);
        prt.anchoredPosition = new Vector2(0f, -180f);
        prt.sizeDelta = new Vector2(760f, 200f);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);

        GameObject textGo = new GameObject("MessageText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(panel.transform, false);
        RectTransform trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(24f, 16f); trt.offsetMax = new Vector2(-24f, -16f);
        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 40;
        tmp.color = Color.white;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 24; tmp.fontSizeMax = 40;

        GameObject mgr = new GameObject("TutorialManager", typeof(TutorialManager));
        SerializedObject so = new SerializedObject(mgr.GetComponent<TutorialManager>());
        so.FindProperty("panel").objectReferenceValue = panel;
        so.FindProperty("messageText").objectReferenceValue = tmp;
        so.FindProperty("tapButton").objectReferenceValue = panel.GetComponent<Button>();

        // درس‌های پیش‌فرض
        SerializedProperty lessons = so.FindProperty("lessons");
        AddLesson(lessons, "Intro_Move", "Drag the joystick to walk around.", "", "", 1, 6f, "");
        AddLesson(lessons, "Intro_Cook", "Put raw patties on the pan. Take them when they are cooked.", "", "", 0, 0f, "");
        AddLesson(lessons, "Intro_Burger", "Stack bun, patty and top bun, then bring the burger to the delivery tray.", "", "", 0, 0f, "");
        AddLesson(lessons, "Intro_Money", "Collect the money. Then step on a glowing zone to unlock something new!", "", "", 2, 40f, "");
        AddLesson(lessons, "Lesson_Cutting", "New station! Cut cheese here and add it to your burgers.", "Zone_CuttingStation", "Intro_Money", 0, 0f, "");
        AddLesson(lessons, "Lesson_Soda", "Soda unlocked! Some customers will ask for a drink.", "Zone_SodaStation", "", 0, 0f, "");
        AddLesson(lessons, "Lesson_Counter", "The ingredient counter holds 4 slots. Workers will use it.", "Zone_Counter4Slot", "", 0, 0f, "");
        AddLesson(lessons, "Lesson_Worker", "A worker is here! Upgrade him at his station to work faster.", "Zone_CookWorker", "", 0, 0f, "");
        AddLesson(lessons, "Lesson_Room", "New room! Buy tables to seat more customers.", "Zone_RoundRoom", "", 0, 0f, "");
        so.ApplyModifiedProperties();

        Undo.RegisterCreatedObjectUndo(panel, "Create Tutorial UI");
        Undo.RegisterCreatedObjectUndo(mgr, "Create Tutorial UI");
        UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        Selection.activeGameObject = mgr;
    }

    private static void AddLesson(SerializedProperty list, string id, string msg, string afterZone, string afterLesson, int endCond, float amount, string endZone)
    {
        list.InsertArrayElementAtIndex(list.arraySize);
        SerializedProperty l = list.GetArrayElementAtIndex(list.arraySize - 1);
        l.FindPropertyRelative("id").stringValue = id;
        l.FindPropertyRelative("message").stringValue = msg;
        l.FindPropertyRelative("startAfterZoneId").stringValue = afterZone;
        l.FindPropertyRelative("startAfterLessonId").stringValue = afterLesson;
        l.FindPropertyRelative("endCondition").enumValueIndex = endCond;
        l.FindPropertyRelative("amount").floatValue = amount;
        l.FindPropertyRelative("endZoneId").stringValue = endZone;
    }
}
#endif
