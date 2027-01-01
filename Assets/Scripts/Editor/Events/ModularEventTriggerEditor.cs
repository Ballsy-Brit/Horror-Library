#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MyGame.Events.EditorTools
{
    /// <summary>
    /// Organised inspector for ModularEventTrigger: collapsible sections, only relevant
    /// fields are shown, and a live status box in Play Mode. Place inside an "Editor" folder.
    /// </summary>
    [CustomEditor(typeof(ModularEventTrigger))]
    public class ModularEventTriggerEditor : Editor
    {
        private SerializedProperty useLook, lookMaxDistance, lookPoint;
        private SerializedProperty useEnemy, monitoredEnemy, fireMode, fireState;
        private SerializedProperty resetOn, resetMode, resetState;
        private SerializedProperty triggerOnce, maxActivations, infinite, cooldown, chance, prerequisite;
        private SerializedProperty sequence;
        private SerializedProperty variantController, variantAction, variantIndex;
        private SerializedProperty debugLogs;

        private void OnEnable()
        {
            useLook = serializedObject.FindProperty("useLookActivation");
            lookMaxDistance = serializedObject.FindProperty("lookMaxDistance");
            lookPoint = serializedObject.FindProperty("lookPoint");
            useEnemy = serializedObject.FindProperty("useEnemyStateActivation");
            monitoredEnemy = serializedObject.FindProperty("monitoredEnemy");
            fireMode = serializedObject.FindProperty("fireOnMovementMode");
            fireState = serializedObject.FindProperty("fireOnStateName");
            resetOn = serializedObject.FindProperty("resetWhenEnemyReachesState");
            resetMode = serializedObject.FindProperty("resetOnMovementMode");
            resetState = serializedObject.FindProperty("resetOnStateName");
            triggerOnce = serializedObject.FindProperty("triggerOnce");
            maxActivations = serializedObject.FindProperty("maxActivations");
            infinite = serializedObject.FindProperty("infiniteActivations");
            cooldown = serializedObject.FindProperty("cooldownTime");
            chance = serializedObject.FindProperty("triggerChance");
            prerequisite = serializedObject.FindProperty("prerequisiteTrigger");
            sequence = serializedObject.FindProperty("eventSequence");
            variantController = serializedObject.FindProperty("roomVariantController");
            variantAction = serializedObject.FindProperty("roomVariantAction");
            variantIndex = serializedObject.FindProperty("roomVariantIndex");
            debugLogs = serializedObject.FindProperty("showDebugLogs");
        }

        private bool Foldout(string key, string title, bool defaultOpen = true)
        {
            string id = "MET_" + key;
            bool open = SessionState.GetBool(id, defaultOpen);
            var style = new GUIStyle(EditorStyles.foldoutHeader);
            bool now = EditorGUILayout.BeginFoldoutHeaderGroup(open, title, style);
            EditorGUILayout.EndFoldoutHeaderGroup();
            if (now != open) SessionState.SetBool(id, now);
            return now;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var t = (ModularEventTrigger)target;

            DrawStatus(t);

            // ---- 1. ACTIVATION ------------------------------------------------
            if (Foldout("activation", "1. Activation  (how it fires)"))
            {
                EditorGUI.indentLevel++;

                if (!useLook.boolValue && !useEnemy.boolValue)
                    EditorGUILayout.HelpBox("Mode: Player Touch. Fires when the Player-tagged object enters this trigger collider.", MessageType.None);

                EditorGUILayout.LabelField("Player Look", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(useLook);
                if (useLook.boolValue)
                {
                    EditorGUILayout.PropertyField(lookMaxDistance);
                    EditorGUILayout.PropertyField(lookPoint);
                    EditorGUILayout.HelpBox("Player touch is disabled while Look is ON.", MessageType.Info);
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Enemy State", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(useEnemy);
                if (useEnemy.boolValue)
                {
                    EditorGUILayout.PropertyField(monitoredEnemy);
                    EditorGUILayout.PropertyField(fireState);
                    using (new EditorGUI.DisabledScope(!string.IsNullOrWhiteSpace(fireState.stringValue)))
                        EditorGUILayout.PropertyField(fireMode);
                    if (monitoredEnemy.objectReferenceValue == null)
                        EditorGUILayout.HelpBox("Assign a Monitored Enemy or this will never fire.", MessageType.Warning);

                    EditorGUILayout.Space(2);
                    EditorGUILayout.PropertyField(resetOn);
                    if (resetOn.boolValue)
                    {
                        EditorGUILayout.PropertyField(resetState);
                        using (new EditorGUI.DisabledScope(!string.IsNullOrWhiteSpace(resetState.stringValue)))
                            EditorGUILayout.PropertyField(resetMode);
                    }
                }
                EditorGUI.indentLevel--;
            }

            // ---- 2. LIMITS ----------------------------------------------------
            if (Foldout("limits", "2. Limits & Conditions  (when it may fire)"))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(triggerOnce);
                if (!triggerOnce.boolValue)
                {
                    EditorGUILayout.PropertyField(infinite);
                    if (!infinite.boolValue) EditorGUILayout.PropertyField(maxActivations);
                    EditorGUILayout.PropertyField(cooldown);
                }
                EditorGUILayout.PropertyField(chance);
                EditorGUILayout.PropertyField(prerequisite);
                EditorGUI.indentLevel--;
            }

            // ---- 3. SEQUENCE --------------------------------------------------
            if (Foldout("sequence", $"3. Event Sequence  ({sequence.arraySize} actions)"))
            {
                EditorGUILayout.PropertyField(sequence, new GUIContent("Actions (run in order)"), true);
            }

            // ---- 4. ROOM VARIANT ---------------------------------------------
            if (Foldout("variant", "4. Room Variant  (optional)", false))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(variantController);
                if (variantController.objectReferenceValue != null)
                {
                    EditorGUILayout.PropertyField(variantAction);
                    if (variantAction.enumValueIndex == (int)ModularEventTrigger.RoomVariantAction.SetVariant)
                        EditorGUILayout.PropertyField(variantIndex);
                }
                EditorGUI.indentLevel--;
            }

            // ---- 5. DEBUG -----------------------------------------------------
            if (Foldout("debug", "5. Debug", false))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(debugLogs);
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawStatus(ModularEventTrigger t)
        {
            if (!Application.isPlaying) return;
            string s = $"Triggered: {t.HasTriggered}   Activations: {t.ActivationCount}   Cooldown: {t.IsOnCooldown}";
            EditorGUILayout.HelpBox(s, MessageType.None);
            if (GUILayout.Button("Reset Trigger")) t.ResetTrigger();
            Repaint();
        }
    }
}
#endif
