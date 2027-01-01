#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MyGame.Quests.EditorTools
{
    /// <summary>Shows only the fields that matter for the chosen quest action.</summary>
    [CustomPropertyDrawer(typeof(QuestAction))]
    public class QuestActionDrawer : PropertyDrawer
    {
        static string[] FieldsFor(QuestActionType t)
        {
            switch (t)
            {
                case QuestActionType.ReportObjective:   return new[] { "objectiveType", "targetId", "amount" };
                case QuestActionType.CompleteObjective: return new[] { "quest", "targetId" };
                case QuestActionType.ShowTitleCard:     return new[] { "titleCard" };
                case QuestActionType.ShowTracker:
                case QuestActionType.HideTracker:
                case QuestActionType.UntrackQuest:      return new string[0];
                default:                                return new[] { "quest" };
            }
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect rect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            SerializedProperty type = property.FindPropertyRelative("type");
            EditorGUI.PropertyField(rect, type, new GUIContent("Quest Action"));
            rect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            EditorGUI.indentLevel++;
            foreach (string f in FieldsFor((QuestActionType)type.enumValueIndex))
            {
                SerializedProperty p = property.FindPropertyRelative(f);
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
            SerializedProperty type = property.FindPropertyRelative("type");
            foreach (string f in FieldsFor((QuestActionType)type.enumValueIndex))
                height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(f), true) + EditorGUIUtility.standardVerticalSpacing;
            return height;
        }
    }

    [CustomPropertyDrawer(typeof(QuestCondition))]
    public class QuestConditionDrawer : PropertyDrawer
    {
        static string[] FieldsFor(QuestConditionType t)
        {
            return t == QuestConditionType.ObjectiveComplete || t == QuestConditionType.ObjectiveNotComplete
                ? new[] { "quest", "objectiveId" }
                : new[] { "quest" };
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect rect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            SerializedProperty type = property.FindPropertyRelative("type");
            EditorGUI.PropertyField(rect, type, new GUIContent("Quest Check"));
            rect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            EditorGUI.indentLevel++;
            foreach (string f in FieldsFor((QuestConditionType)type.enumValueIndex))
            {
                SerializedProperty p = property.FindPropertyRelative(f);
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
            SerializedProperty type = property.FindPropertyRelative("type");
            foreach (string f in FieldsFor((QuestConditionType)type.enumValueIndex))
                height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(f), true) + EditorGUIUtility.standardVerticalSpacing;
            return height;
        }
    }
}
#endif
