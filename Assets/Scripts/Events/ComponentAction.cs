using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace MyGame.Events
{
    [Serializable]
    public class ActionArgument
    {
        public float number;
        public string text;
        public Vector4 vector;
        public UnityEngine.Object reference;
    }

    /// <summary>
    /// "On this object or component, do this": call any public method, or set any public
    /// property or field. Chosen from dropdowns in the inspector.
    /// </summary>
    [Serializable]
    public class ComponentAction
    {
        public float delay;
        public UnityEngine.Object target;   // a GameObject or one of its components
        public string member;
        public List<ActionArgument> arguments = new List<ActionArgument>();

        static readonly Type[] Hidden = { typeof(object), typeof(UnityEngine.Object), typeof(Component), typeof(MonoBehaviour) };

        public static bool Supports(Type t) =>
            t == typeof(bool) || t == typeof(int) || t == typeof(float) || t == typeof(string) || t.IsEnum ||
            t == typeof(Vector2) || t == typeof(Vector3) || t == typeof(Color) || typeof(UnityEngine.Object).IsAssignableFrom(t);

        public static string Key(MemberInfo m)
        {
            if (m is MethodInfo method)
                return "M:" + m.Name + "(" + string.Join(",", method.GetParameters().Select(p => p.ParameterType.FullName)) + ")";
            return (m is PropertyInfo ? "P:" : "F:") + m.Name;
        }

        /// <summary>Everything that can be done with this type.</summary>
        public static List<MemberInfo> Members(Type type)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            var list = new List<MemberInfo>();

            list.AddRange(type.GetMethods(flags).Where(m =>
                !m.IsSpecialName && !m.IsGenericMethod && !Hidden.Contains(m.DeclaringType) &&
                !m.Name.StartsWith("Get") && !m.IsDefined(typeof(ObsoleteAttribute)) &&
                m.GetParameters().All(p => Supports(p.ParameterType))));

            list.AddRange(type.GetProperties(flags).Where(p =>
                p.GetSetMethod() != null && p.GetIndexParameters().Length == 0 && !Hidden.Contains(p.DeclaringType) &&
                !p.IsDefined(typeof(ObsoleteAttribute)) && Supports(p.PropertyType)));

            list.AddRange(type.GetFields(flags).Where(f => !f.IsInitOnly && Supports(f.FieldType)));
            return list;
        }

        public void Run()
        {
            if (target == null || string.IsNullOrEmpty(member)) return;

            MemberInfo found = Members(target.GetType()).FirstOrDefault(m => Key(m) == member);
            if (found == null)
            {
                Debug.LogWarning($"ComponentAction: '{member}' was not found on {target}. Was it renamed?", target);
                return;
            }

            try
            {
                if (found is MethodInfo method)
                    method.Invoke(target, method.GetParameters().Select((p, i) => Value(p.ParameterType, i)).ToArray());
                else if (found is PropertyInfo property)
                    property.SetValue(target, Value(property.PropertyType, 0));
                else if (found is FieldInfo field)
                    field.SetValue(target, Value(field.FieldType, 0));
            }
            catch (Exception ex) { Debug.LogException(ex, target); }
        }

        object Value(Type t, int index)
        {
            ActionArgument a = index < arguments.Count ? arguments[index] : new ActionArgument();
            if (t == typeof(bool)) return a.number != 0f;
            if (t == typeof(int)) return Mathf.RoundToInt(a.number);
            if (t == typeof(float)) return a.number;
            if (t == typeof(string)) return a.text ?? "";
            if (t.IsEnum) return Enum.ToObject(t, Mathf.RoundToInt(a.number));
            if (t == typeof(Vector2)) return (Vector2)a.vector;
            if (t == typeof(Vector3)) return (Vector3)a.vector;
            if (t == typeof(Color)) return (Color)a.vector;
            return a.reference == null ? null : a.reference;
        }
    }
}
