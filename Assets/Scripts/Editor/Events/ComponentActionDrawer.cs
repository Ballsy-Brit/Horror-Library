using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MyGame.Events.EditorTools
{
    /// <summary>Object, then component, then function, then its values.</summary>
    [CustomPropertyDrawer(typeof(ComponentAction))]
    public class ComponentActionDrawer : PropertyDrawer
    {
        static float Line => EditorGUIUtility.singleLineHeight + 2f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var target = property.FindPropertyRelative("target").objectReferenceValue;
            int lines = 2; // delay, object
            if (target != null)
                lines += 2 + Parameters(Selected(target, property.FindPropertyRelative("member").stringValue)).Count;
            return lines * Line + 6f;
        }

        public override void OnGUI(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(rect, label, property);
            var row = new Rect(rect.x, rect.y + 2f, rect.width, EditorGUIUtility.singleLineHeight);
            var delay = property.FindPropertyRelative("delay");
            var target = property.FindPropertyRelative("target");
            var member = property.FindPropertyRelative("member");
            var arguments = property.FindPropertyRelative("arguments");

            delay.floatValue = Mathf.Max(0f, EditorGUI.FloatField(row, "Delay (seconds)", delay.floatValue));
            row.y += Line;

            EditorGUI.BeginChangeCheck();
            var picked = EditorGUI.ObjectField(row, "Object", target.objectReferenceValue, typeof(UnityEngine.Object), true);
            if (EditorGUI.EndChangeCheck())
            {
                target.objectReferenceValue = picked;
                member.stringValue = "";
                arguments.ClearArray();
            }
            row.y += Line;

            if (target.objectReferenceValue != null)
            {
                ComponentPopup(row, target, member, arguments);
                row.y += Line;
                MemberPopup(row, target.objectReferenceValue, member, arguments);
                row.y += Line;

                var parameters = Parameters(Selected(target.objectReferenceValue, member.stringValue));
                if (arguments.arraySize < parameters.Count) arguments.arraySize = parameters.Count;
                for (int i = 0; i < parameters.Count; i++, row.y += Line)
                    ValueField(row, parameters[i].name, parameters[i].type, arguments.GetArrayElementAtIndex(i));
            }
            EditorGUI.EndProperty();
        }

        static void ComponentPopup(Rect row, SerializedProperty target, SerializedProperty member, SerializedProperty arguments)
        {
            UnityEngine.Object current = target.objectReferenceValue;
            GameObject go = current as GameObject;
            if (go == null && current is Component component) go = component.gameObject;
            if (go == null) { EditorGUI.LabelField(row, "Component", current.GetType().Name); return; }

            var choices = new List<UnityEngine.Object> { go };
            choices.AddRange(go.GetComponents<Component>().Where(c => c != null));
            var names = choices.Select((c, i) => $"{i + 1}. {c.GetType().Name}").ToArray();

            int index = choices.IndexOf(current);
            int next = EditorGUI.Popup(row, "Component", index, names);
            if (next == index) return;
            target.objectReferenceValue = choices[next];
            member.stringValue = "";
            arguments.ClearArray();
        }

        static void MemberPopup(Rect row, UnityEngine.Object target, SerializedProperty member, SerializedProperty arguments)
        {
            var members = ComponentAction.Members(target.GetType()).OrderBy(m => m is MethodInfo).ThenBy(m => m.Name).ToList();
            var names = members.Select(m => m is MethodInfo method
                ? $"Call/{m.Name} ({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name))})"
                : $"Set/{m.Name}").ToArray();

            int index = members.FindIndex(m => ComponentAction.Key(m) == member.stringValue);
            int next = EditorGUI.Popup(row, "Function", index, names);
            if (next == index) return;
            member.stringValue = ComponentAction.Key(members[next]);
            arguments.ClearArray();
        }

        static MemberInfo Selected(UnityEngine.Object target, string key) =>
            ComponentAction.Members(target.GetType()).FirstOrDefault(m => ComponentAction.Key(m) == key);

        static List<(string name, Type type)> Parameters(MemberInfo member)
        {
            if (member is MethodInfo method) return method.GetParameters().Select(p => (p.Name, p.ParameterType)).ToList();
            if (member is PropertyInfo property) return new List<(string, Type)> { (property.Name, property.PropertyType) };
            if (member is FieldInfo field) return new List<(string, Type)> { (field.Name, field.FieldType) };
            return new List<(string, Type)>();
        }

        static void ValueField(Rect row, string name, Type type, SerializedProperty argument)
        {
            var number = argument.FindPropertyRelative("number");
            var text = argument.FindPropertyRelative("text");
            var vector = argument.FindPropertyRelative("vector");
            var reference = argument.FindPropertyRelative("reference");
            string label = ObjectNames.NicifyVariableName(name);

            EditorGUI.BeginChangeCheck();
            if (type == typeof(bool))
            {
                bool value = EditorGUI.Toggle(row, label, number.floatValue != 0f);
                if (EditorGUI.EndChangeCheck()) number.floatValue = value ? 1f : 0f;
            }
            else if (type == typeof(int))
            {
                int value = EditorGUI.IntField(row, label, Mathf.RoundToInt(number.floatValue));
                if (EditorGUI.EndChangeCheck()) number.floatValue = value;
            }
            else if (type == typeof(float))
            {
                float value = EditorGUI.FloatField(row, label, number.floatValue);
                if (EditorGUI.EndChangeCheck()) number.floatValue = value;
            }
            else if (type == typeof(string))
            {
                string value = EditorGUI.TextField(row, label, text.stringValue);
                if (EditorGUI.EndChangeCheck()) text.stringValue = value;
            }
            else if (type.IsEnum)
            {
                var values = Enum.GetValues(type).Cast<object>().Select(Convert.ToInt32).ToArray();
                int value = EditorGUI.IntPopup(row, label, Mathf.RoundToInt(number.floatValue), Enum.GetNames(type), values);
                if (EditorGUI.EndChangeCheck()) number.floatValue = value;
            }
            else if (type == typeof(Vector2))
            {
                Vector2 value = EditorGUI.Vector2Field(row, label, vector.vector4Value);
                if (EditorGUI.EndChangeCheck()) vector.vector4Value = value;
            }
            else if (type == typeof(Vector3))
            {
                Vector3 value = EditorGUI.Vector3Field(row, label, vector.vector4Value);
                if (EditorGUI.EndChangeCheck()) vector.vector4Value = value;
            }
            else if (type == typeof(Color))
            {
                Color value = EditorGUI.ColorField(row, label, vector.vector4Value);
                if (EditorGUI.EndChangeCheck()) vector.vector4Value = value;
            }
            else
            {
                var value = EditorGUI.ObjectField(row, label, reference.objectReferenceValue, type, true);
                if (EditorGUI.EndChangeCheck()) reference.objectReferenceValue = value;
            }
        }
    }
}
