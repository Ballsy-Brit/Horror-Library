using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyGame.World.EditorTools
{
    [CustomEditor(typeof(Transformer))]
    public class TransformerEditor : Editor
    {
        static readonly string[] Tabs = { "Poses", "Curves", "Playback", "Events" };
        static readonly string[] Channels = { "position", "rotation", "scale" };
        static int tab;

        Transformer tr;
        bool previewing, previewOpening = true;
        float scrub;
        Vector3 savedPosition, savedScale;
        Quaternion savedRotation;

        void OnEnable()
        {
            tr = (Transformer)target;
            if (!Application.isPlaying && tr.UpgradeData()) EditorUtility.SetDirty(tr);
            EditorSceneManager.sceneSaving += OnSaving;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        void OnDisable()
        {
            EndPreview();
            EditorSceneManager.sceneSaving -= OnSaving;
            EditorApplication.playModeStateChanged -= OnPlayMode;
        }

        void OnSaving(Scene scene, string path) => EndPreview();
        void OnPlayMode(PlayModeStateChange state) => EndPreview();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUILayout.VerticalScope("box"))
            {
                Field("target");
                Field("space");
                using (new EditorGUILayout.HorizontalScope())
                    foreach (string name in Channels)
                    {
                        var enabled = Prop(name + ".enabled");
                        enabled.boolValue = GUILayout.Toggle(enabled.boolValue, ObjectNames.NicifyVariableName(name), "Button", GUILayout.Height(22));
                    }
            }
            serializedObject.ApplyModifiedProperties();

            PreviewBox();

            tab = GUILayout.Toolbar(tab, Tabs);
            serializedObject.Update();
            using (new EditorGUILayout.VerticalScope("box"))
            {
                if (tab == 0) PosesTab();
                else if (tab == 1) CurvesTab();
                else if (tab == 2) PlaybackTab();
                else { Field("onOpened"); Field("onClosed"); }
            }
            serializedObject.ApplyModifiedProperties();
        }

        // ───────────── Preview ─────────────

        void PreviewBox()
        {
            if (Application.isPlaying)
            {
                using (new EditorGUILayout.HorizontalScope("box"))
                {
                    if (GUILayout.Button("Open")) tr.Open();
                    if (GUILayout.Button("Close")) tr.Close();
                    if (GUILayout.Button("Stop")) tr.Stop();
                }
                return;
            }

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUI.BeginChangeCheck();
                previewOpening = GUILayout.Toolbar(previewOpening ? 0 : 1, new[] { "Preview opening", "Preview closing" }) == 0;
                scrub = EditorGUILayout.Slider("Scrub time", scrub, 0f, 1f);
                if (EditorGUI.EndChangeCheck()) Preview();

                if (previewing && GUILayout.Button("End preview")) EndPreview();
            }
        }

        void Preview()
        {
            Transform t = tr.Target;
            if (!previewing)
            {
                savedPosition = t.localPosition;
                savedRotation = t.localRotation;
                savedScale = t.localScale;
                previewing = true;
                tr.Bind();
            }
            tr.Sample(scrub, previewOpening);
            SceneView.RepaintAll();
        }

        void EndPreview()
        {
            if (!previewing || tr == null) return;
            previewing = false;
            scrub = 0f;
            Transform t = tr.Target;
            t.localPosition = savedPosition;
            t.localRotation = savedRotation;
            t.localScale = savedScale;
            SceneView.RepaintAll();
        }

        // ───────────── Tabs ─────────────

        void PosesTab()
        {
            bool drawn = false;
            for (int i = 0; i < Channels.Length; i++)
            {
                string name = Channels[i];
                if (!Prop(name + ".enabled").boolValue) continue;
                drawn = true;

                using (new EditorGUILayout.VerticalScope("helpbox"))
                {
                    GUILayout.Label(ObjectNames.NicifyVariableName(name), EditorStyles.boldLabel);
                    int channel = i;
                    bool waiting = tr.CanCaptureOpen(channel);
                    using (new EditorGUI.DisabledScope(previewing || Application.isPlaying))
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Capture Closed")) Change("Capture Closed", () => tr.CaptureClosed(channel));
                        using (new EditorGUI.DisabledScope(!waiting))
                            if (GUILayout.Button("Capture Open")) Change("Capture Open", () => tr.CaptureOpen(channel));
                        if (GUILayout.Button("Swap", GUILayout.Width(50))) Change("Swap Poses", () => tr.SwapPoses(channel));
                    }
                    serializedObject.Update();

                    if (waiting) EditorGUILayout.HelpBox("Now move it to the open pose and press Capture Open.", MessageType.Warning);
                    if (i == 0) Row("Move by", name + ".delta");
                    else if (i == 1) Row("Turn (deg)", name + ".turn");
                    else Row("Scale \u00d7", name + ".delta");
                }
            }
            if (!drawn) EditorGUILayout.HelpBox("Switch on Position, Rotation or Scale above.", MessageType.Info);
            else EditorGUILayout.LabelField("Where the object is placed = closed.", EditorStyles.miniLabel);
        }

        void CurvesTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("", GUILayout.Width(65));
                GUILayout.Label("Opening", EditorStyles.boldLabel);
                GUILayout.Label("Closing", EditorStyles.boldLabel);
            }
            foreach (string name in Channels)
            {
                if (!Prop(name + ".enabled").boolValue) continue;
                using (new EditorGUILayout.HorizontalScope("helpbox"))
                {
                    GUILayout.Label(ObjectNames.NicifyVariableName(name), GUILayout.Width(60));
                    foreach (string curve in new[] { ".openCurve", ".closeCurve" })
                    {
                        var p = Prop(name + curve);
                        EditorGUILayout.PropertyField(p, GUIContent.none, GUILayout.Height(45), GUILayout.MinWidth(60));
                    }
                }
            }
        }

        void PlaybackTab()
        {
            var mode = Prop("playMode");
            mode.enumValueIndex = GUILayout.Toolbar(mode.enumValueIndex, new[] { "Once", "Loop", "Ping Pong" });

            EditorGUILayout.Space(4);
            Field("openDuration");
            Field("closeDuration");
            Field("startDelay");
            if (mode.enumValueIndex != 0)
            {
                Field("cycles");
                Field("pause");
            }
            Field("playOnStart");
            Field("startOpen");
            Field("ignoreTimeScale");
            if (!Prop("playOnStart").boolValue)
                EditorGUILayout.HelpBox("It starts when something calls Open, Play or Toggle.", MessageType.None);
        }

        // ───────────── Helpers ─────────────

        SerializedProperty Prop(string path) => serializedObject.FindProperty(path);

        void Field(string path) => EditorGUILayout.PropertyField(Prop(path), true);

        void Row(string label, string path)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, GUILayout.Width(75));
                EditorGUILayout.PropertyField(Prop(path), GUIContent.none);
            }
        }

        void Change(string undoName, System.Action action)
        {
            // Capture and Swap can move the object, so record both.
            Undo.RecordObjects(new Object[] { tr, tr.Target }, undoName);
            action();
            EditorUtility.SetDirty(tr);
            PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
            PrefabUtility.RecordPrefabInstancePropertyModifications(tr.Target);
        }
    }
}
