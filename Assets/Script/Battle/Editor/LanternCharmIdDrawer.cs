using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Dropdown charm Vault (hadiah battle) untuk BattleEncounterData.rewardCharmId.
[CustomPropertyDrawer(typeof(LanternCharmIdAttribute))]
public sealed class LanternCharmIdDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        var ids = new List<string> { string.Empty };
        var names = new List<GUIContent> { new GUIContent("None") };

        foreach (LanternCharm charm in LanternCharmCatalog.All)
        {
            if (!charm.FromBattle) continue;
            ids.Add(charm.id);
            names.Add(new GUIContent($"{charm.name}   ({charm.foundIn})"));
        }

        int index = ids.IndexOf(property.stringValue);
        if (index < 0)
        {
            // Id lama/tidak dikenal tetap terlihat supaya tidak hilang diam-diam.
            ids.Add(property.stringValue);
            names.Add(new GUIContent(property.stringValue + " (unknown)"));
            index = ids.Count - 1;
        }

        EditorGUI.BeginProperty(position, label, property);
        int picked = EditorGUI.Popup(position, label, index, names.ToArray());
        if (picked != index) property.stringValue = ids[picked];
        EditorGUI.EndProperty();
    }
}
