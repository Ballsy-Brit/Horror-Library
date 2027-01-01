#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MyGame.NPC.EditorTools
{
    /// <summary>
    /// Shows only the fields that matter for the chosen action type, so a "Give Item" doesn't drown in
    /// flag/event/target fields. Same approach as EventSequenceItemDrawer.
    /// </summary>
    [CustomPropertyDrawer(typeof(NPCAction))]
    public class NPCActionDrawer : PropertyDrawer
    {
        private static string[] FieldsFor(NPCActionType t)
        {
            switch (t)
            {
                case NPCActionType.GiveItem:         return new[] { "item", "amount", "failEventId" };
                case NPCActionType.TakeItem:         return new[] { "item", "failEventId" };
                case NPCActionType.SetFlag:          return new[] { "key", "value" };
                case NPCActionType.IncrementFlag:    return new[] { "key", "value" };
                case NPCActionType.ClearFlag:        return new[] { "key" };
                case NPCActionType.RaiseEvent:       return new[] { "eventId" };
                case NPCActionType.EnableEntry:
                case NPCActionType.DisableEntry:
                case NPCActionType.ResetEntry:
                case NPCActionType.EnableBarkEntry:
                case NPCActionType.DisableBarkEntry: return new[] { "targetCharacterId", "entryId" };
                case NPCActionType.StartDialogue:
                case NPCActionType.Bark:             return new[] { "targetCharacterId", "entryId" };
                case NPCActionType.Quest:                 return new[] { "questAction" };
                default:                                  return new string[0];
            }
        }

        private static string QuestActionSummary(SerializedProperty qa)
        {
            if (qa == null) return "";
            SerializedProperty type = qa.FindPropertyRelative("type");
            SerializedProperty quest = qa.FindPropertyRelative("quest");
            string t = type.enumDisplayNames[type.enumValueIndex];
            return quest.objectReferenceValue != null ? $"{t} ({quest.objectReferenceValue.name})" : t;
        }

        private static GUIContent BuildLabel(SerializedProperty property)
        {
            SerializedProperty typeProp = property.FindPropertyRelative("type");
            string typeName = typeProp.enumDisplayNames[typeProp.enumValueIndex];
            string detail = "";

            var t = (NPCActionType)typeProp.enumValueIndex;
            if (t == NPCActionType.GiveItem || t == NPCActionType.TakeItem)
            {
                Object item = property.FindPropertyRelative("item").objectReferenceValue;
                detail = item != null ? item.name : "(no item)";
            }
            else if (t == NPCActionType.SetFlag || t == NPCActionType.IncrementFlag || t == NPCActionType.ClearFlag)
                detail = property.FindPropertyRelative("key").stringValue;
            else if (t == NPCActionType.RaiseEvent)
                detail = property.FindPropertyRelative("eventId").stringValue;
            else if (t == NPCActionType.Quest)
                detail = QuestActionSummary(property.FindPropertyRelative("questAction"));
            else
                detail = property.FindPropertyRelative("entryId").stringValue;

            return new GUIContent(string.IsNullOrEmpty(detail) ? typeName : $"{typeName}: {detail}");
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect rect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, BuildLabel(property), true);
            rect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;

                SerializedProperty typeProp = property.FindPropertyRelative("type");
                DrawProp(ref rect, typeProp);
                DrawProp(ref rect, property.FindPropertyRelative("delay"));

                foreach (string field in FieldsFor((NPCActionType)typeProp.enumValueIndex))
                    DrawProp(ref rect, property.FindPropertyRelative(field));

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (!property.isExpanded) return height;

            height += EditorGUIUtility.standardVerticalSpacing;

            SerializedProperty typeProp = property.FindPropertyRelative("type");
            height += PropHeight(typeProp);
            height += PropHeight(property.FindPropertyRelative("delay"));

            foreach (string field in FieldsFor((NPCActionType)typeProp.enumValueIndex))
                height += PropHeight(property.FindPropertyRelative(field));

            return height;
        }

        private static float PropHeight(SerializedProperty p)
            => EditorGUI.GetPropertyHeight(p, true) + EditorGUIUtility.standardVerticalSpacing;

        private static void DrawProp(ref Rect rect, SerializedProperty p)
        {
            float h = EditorGUI.GetPropertyHeight(p, true);
            rect.height = h;
            EditorGUI.PropertyField(rect, p, true);
            rect.y += h + EditorGUIUtility.standardVerticalSpacing;
        }
    }

    /// <summary>Shows key/value for flag conditions and the item field for inventory conditions.</summary>
    [CustomPropertyDrawer(typeof(NPCCondition))]
    public class NPCConditionDrawer : PropertyDrawer
    {
        private static string[] FieldsFor(NPCConditionType t)
        {
            switch (t)
            {
                case NPCConditionType.FlagSet:
                case NPCConditionType.FlagNotSet:        return new[] { "key" };
                case NPCConditionType.IntEquals:
                case NPCConditionType.IntNotEquals:
                case NPCConditionType.IntGreaterOrEqual:
                case NPCConditionType.IntLessThan:       return new[] { "key", "value" };
                case NPCConditionType.QuestState:             return new[] { "questCondition" };
                default:                                      return new[] { "item" }; // Player... item conditions
            }
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect rect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            SerializedProperty typeProp = property.FindPropertyRelative("type");

            EditorGUI.PropertyField(rect, typeProp, label);
            rect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            EditorGUI.indentLevel++;
            foreach (string field in FieldsFor((NPCConditionType)typeProp.enumValueIndex))
            {
                SerializedProperty p = property.FindPropertyRelative(field);
                float h = EditorGUI.GetPropertyHeight(p, true);
                rect.height = h;
                EditorGUI.PropertyField(rect, p, true);
                rect.y += h + EditorGUIUtility.standardVerticalSpacing;
            }
            EditorGUI.indentLevel--;

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            SerializedProperty typeProp = property.FindPropertyRelative("type");

            foreach (string field in FieldsFor((NPCConditionType)typeProp.enumValueIndex))
                height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(field), true) + EditorGUIUtility.standardVerticalSpacing;

            return height;
        }
    }
}
#endif
