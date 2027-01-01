using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FMODUnity;

namespace MyGame.Audio.EditorTools
{
    /// <summary>
    /// Custom inspector for BGMContainerSO that adds a "Refresh Parameters From FMOD Event"
    /// button per track. This reads the actual parameter list (e.g. IndoorAmount,
    /// ThunderIntensity) straight from the assigned FMOD event's metadata and populates
    /// BGMTrackDef.parameters, preserving any values you've already set for parameters
    /// that still exist.
    ///
    /// Place this script inside an "Editor" folder in your project.
    /// </summary>
    [CustomEditor(typeof(BGMContainerSO))]
    public class BGMContainerSOEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty tracksProp = serializedObject.FindProperty("tracks");

            for (int i = 0; i < tracksProp.arraySize; i++)
            {
                SerializedProperty trackProp = tracksProp.GetArrayElementAtIndex(i);
                SerializedProperty trackIdProp = trackProp.FindPropertyRelative("trackId");
                SerializedProperty eventRefProp = trackProp.FindPropertyRelative("eventReference");
                SerializedProperty parametersProp = trackProp.FindPropertyRelative("parameters");

                EditorGUILayout.Space(8);
                string label = string.IsNullOrEmpty(trackIdProp.stringValue) ? $"Track {i}" : trackIdProp.stringValue;
                EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

                EditorGUILayout.PropertyField(trackProp, true);

                using (new EditorGUI.DisabledScope(eventRefProp.FindPropertyRelative("Path").stringValue == string.Empty))
                {
                    if (GUILayout.Button($"Refresh Parameters From FMOD Event ({label})"))
                    {
                        RefreshParameters(eventRefProp, parametersProp);
                    }
                }
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Add Track"))
            {
                tracksProp.arraySize++;
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void RefreshParameters(SerializedProperty eventRefProp, SerializedProperty parametersProp)
        {
            string path = eventRefProp.FindPropertyRelative("Path").stringValue;
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning("[BGMContainerSOEditor] Assign an FMOD Event before refreshing parameters.");
                return;
            }

            EditorEventRef eventRef = EventManager.EventFromPath(path);
            if (eventRef == null)
            {
                Debug.LogWarning($"[BGMContainerSOEditor] Could not find FMOD event metadata for path '{path}'. Make sure your FMOD banks are built and the FMOD project is linked.");
                return;
            }

            // Preserve existing values for parameters that still exist on the event.
            var existingValues = new Dictionary<string, float>();
            for (int i = 0; i < parametersProp.arraySize; i++)
            {
                SerializedProperty p = parametersProp.GetArrayElementAtIndex(i);
                existingValues[p.FindPropertyRelative("parameterName").stringValue] = p.FindPropertyRelative("value").floatValue;
            }

            parametersProp.ClearArray();
            for (int i = 0; i < eventRef.Parameters.Count; i++)
            {
                EditorParamRef paramRef = eventRef.Parameters[i];

                parametersProp.InsertArrayElementAtIndex(i);
                SerializedProperty newElement = parametersProp.GetArrayElementAtIndex(i);

                newElement.FindPropertyRelative("parameterName").stringValue = paramRef.Name;
                newElement.FindPropertyRelative("minValue").floatValue = paramRef.Min;
                newElement.FindPropertyRelative("maxValue").floatValue = paramRef.Max;
                newElement.FindPropertyRelative("value").floatValue =
                    existingValues.TryGetValue(paramRef.Name, out float existing) ? existing : paramRef.Default;
            }

            Debug.Log($"[BGMContainerSOEditor] Refreshed {eventRef.Parameters.Count} parameter(s) from '{path}'.");
        }
    }
}
