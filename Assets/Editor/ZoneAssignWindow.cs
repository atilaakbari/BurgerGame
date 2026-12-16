#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// پنجره‌ی کمکی برای وصل کردن سریع چیزها به زون‌ها. منوی: Burger > Progression > Zone Assign Window
// کار با اون: تو Hierarchy چیزایی که باید با این زون باز بشن رو انتخاب کن (Ctrl+کلیک)،
// زون رو از لیست بزن، دکمه‌ی «اضافه کن» رو بزن. اشیا خودکار غیرفعال می‌شن و می‌رن تو Objects To Reveal.
public class ZoneAssignWindow : EditorWindow
{
    private List<UnlockZone> zones = new List<UnlockZone>();
    private string[] names = new string[0];
    private int index;
    private Vector2 scroll;

    [MenuItem("Burger/Progression/Zone Assign Window")]
    public static void Open()
    {
        GetWindow<ZoneAssignWindow>("Zone Assign");
    }

    private void OnFocus() { Refresh(); }

    private void Refresh()
    {
        zones = Object.FindObjectsByType<UnlockZone>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderBy(z => z.name).ToList();
        names = zones.Select(z => z.name).ToArray();
        index = Mathf.Clamp(index, 0, Mathf.Max(0, names.Length - 1));
    }

    private void OnGUI()
    {
        if (zones.Count == 0)
        {
            EditorGUILayout.HelpBox("زونی تو صحنه نیست. اول Create Unlock Zones رو بزن.", MessageType.Info);
            if (GUILayout.Button("Refresh")) Refresh();
            return;
        }

        index = EditorGUILayout.Popup("Zone", index, names);
        UnlockZone zone = zones[index];

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("انتخاب‌شده‌ها تو Hierarchy: " + Selection.gameObjects.Length);

        if (GUILayout.Button("اضافه کن به Objects To Reveal (و غیرفعالشون کن)"))
            AddSelected(zone);

        if (GUILayout.Button("زون رو بذار روی اولین چیز انتخاب‌شده"))
        {
            if (Selection.activeGameObject != null)
            {
                Undo.RecordObject(zone.transform, "Move Zone");
                Vector3 p = Selection.activeGameObject.transform.position;
                zone.transform.position = new Vector3(p.x, 0.05f, p.z);
            }
        }

        if (GUILayout.Button("برو سمت این زون (Select)"))
            Selection.activeGameObject = zone.gameObject;

        EditorGUILayout.Space();
        SerializedObject so = new SerializedObject(zone);
        SerializedProperty list = so.FindProperty("objectsToReveal");
        EditorGUILayout.LabelField("الان تو Objects To Reveal (" + list.arraySize + "):");
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < list.arraySize; i++)
        {
            Object o = list.GetArrayElementAtIndex(i).objectReferenceValue;
            EditorGUILayout.LabelField("• " + (o != null ? o.name : "(خالی)"));
        }
        EditorGUILayout.EndScrollView();
    }

    private void AddSelected(UnlockZone zone)
    {
        SerializedObject so = new SerializedObject(zone);
        SerializedProperty list = so.FindProperty("objectsToReveal");

        foreach (GameObject go in Selection.gameObjects)
        {
            if (go == zone.gameObject) continue;

            bool has = false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == go) has = true;

            if (has) continue;

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = go;

            Undo.RecordObject(go, "Deactivate");
            go.SetActive(false);
            EditorUtility.SetDirty(go);
        }

        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
    }
}
#endif
