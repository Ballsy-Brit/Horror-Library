#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MyGame.Saving.EditorTools
{
    /// <summary>
    /// DIAGNOSTIC ONLY (safe to delete afterwards).
    /// Writes  <project>/Library/PlayModeLog.txt . On every play mode change it wraps every OTHER script's
    /// playModeStateChanged handler (yours, ProBuilder, FMOD, Cinemachine...) with BEGIN / END lines + timing.
    /// If the editor freezes, force-quit Unity: the last "BEGIN ..." line with no matching "END" is the culprit.
    /// </summary>
    [InitializeOnLoad]
    static class PlayModeExitLogger
    {
        static readonly string path = Path.Combine(Directory.GetCurrentDirectory(), "Library", "PlayModeLog.txt");
        static readonly FieldInfo evtField = typeof(EditorApplication).GetField("playModeStateChanged", BindingFlags.NonPublic | BindingFlags.Static);

        static PlayModeExitLogger()
        {
            Write("---- domain loaded (scripts reloaded)");
            EditorApplication.playModeStateChanged += OnState;
            EditorApplication.quitting += () => Write("editor quitting");
            EditorApplication.delayCall += WrapSubscribers;
        }

        static void OnState(PlayModeStateChange s)
        {
            Write("playMode: " + s);
            WrapSubscribers();   // so the NEXT state change reports every handler
        }

        static void WrapSubscribers()
        {
            if (evtField == null) { Write("(cannot inspect handlers: field not found in this Unity version)"); return; }
            var del = evtField.GetValue(null) as Delegate;
            if (del == null) return;

            foreach (var d in del.GetInvocationList())
            {
                var original = d as Action<PlayModeStateChange>;
                if (original == null) continue;

                Type type = original.Method.DeclaringType;
                string typeName = type != null ? type.FullName : "?";
                if (typeName.StartsWith("PlayModeExitLogger")) continue;   // ourselves, or an already-installed wrapper

                string label = (type != null ? type.Assembly.GetName().Name : "?") + " :: " + typeName + "." + original.Method.Name;
                Action<PlayModeStateChange> wrapper = st =>
                {
                    var t0 = DateTime.Now;
                    Write("   BEGIN " + label + "  [" + st + "]");
                    try { original(st); }
                    finally { Write("   END   " + label + "  (" + (DateTime.Now - t0).TotalMilliseconds.ToString("0") + " ms)"); }
                };

                EditorApplication.playModeStateChanged -= original;
                EditorApplication.playModeStateChanged += wrapper;
            }
        }

        static void Write(string msg)
        {
            try { File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg + Environment.NewLine); }
            catch { /* never break the editor over a log line */ }
        }
    }
}
#endif
