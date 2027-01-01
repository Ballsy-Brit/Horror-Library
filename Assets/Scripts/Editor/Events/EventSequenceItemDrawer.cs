using UnityEditor;
using UnityEngine;

namespace MyGame.Events.EditorTools
{
    [CustomPropertyDrawer(typeof(EventSequenceItem))]
    public class EventSequenceItemDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect innerRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);

            // Draw Foldout
            property.isExpanded = EditorGUI.Foldout(innerRect, property.isExpanded, label);
            innerRect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;

                SerializedProperty actionType = property.FindPropertyRelative("actionType");

                DrawProp(ref innerRect, actionType);
                DrawProp(ref innerRect, property.FindPropertyRelative("preDelay"));
                DrawProp(ref innerRect, property.FindPropertyRelative("postDelay"));
                DrawProp(ref innerRect, property.FindPropertyRelative("startAfterPreviousAction"));

                // Add a small gap before references
                innerRect.y += 4;

                // Draw fields specifically based on the Enum selected
                int enumIndex = actionType.enumValueIndex;
                EventSequenceItem.EventActionType type = (EventSequenceItem.EventActionType)enumIndex;

                switch (type)
                {
                    case EventSequenceItem.EventActionType.EnableObject:
                    case EventSequenceItem.EventActionType.DisableObject:
                    case EventSequenceItem.EventActionType.ToggleObject:
                    case EventSequenceItem.EventActionType.EnableCollider:
                    case EventSequenceItem.EventActionType.DisableCollider:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetObject"));
                        break;

                    case EventSequenceItem.EventActionType.ActivateEnemyTriggerMode:
                    case EventSequenceItem.EventActionType.DeactivateEnemyTriggerMode:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetEnemy"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetAdvancedEnemy"));
                        break;

                    case EventSequenceItem.EventActionType.TeleportObject:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetObject"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("destinationTarget"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("spawnOffset"));
                        break;

                    case EventSequenceItem.EventActionType.MoveObject:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetObject"));
                        SerializedProperty movePathType = property.FindPropertyRelative("movePathType");
                        DrawProp(ref innerRect, movePathType);
                        if ((EventSequenceItem.MovePathType)movePathType.enumValueIndex == EventSequenceItem.MovePathType.PointToPoint)
                            DrawProp(ref innerRect, property.FindPropertyRelative("moveDestination"));
                        else
                            DrawProp(ref innerRect, property.FindPropertyRelative("moveSpline"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("moveSpeed"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("moveSpeedCurve"));
                        break;

                    case EventSequenceItem.EventActionType.SpawnObject:
                        DrawProp(ref innerRect, property.FindPropertyRelative("spawnPrefab"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("destinationTarget"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("spawnOffset"));
                        break;

                    case EventSequenceItem.EventActionType.ForceOpenDoor:
                    case EventSequenceItem.EventActionType.ForceCloseDoor:
                    case EventSequenceItem.EventActionType.ForceUnlockDoor:
                    case EventSequenceItem.EventActionType.ForceLockDoor:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetDoor"));
                        break;

                    case EventSequenceItem.EventActionType.PlayAudio:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetEventEmitter"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("customFMODEvent"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("audioVolume"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("audioPitch"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("audioOffset"));
                        break;

                    case EventSequenceItem.EventActionType.StopAudio:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetEventEmitter"));
                        break;

                    case EventSequenceItem.EventActionType.PlayAnimation:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetAnimationObject"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("animationClip"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("animationCrossfade"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("animationUseRootMotion"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("animationStartOffset"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("animationEndOffset"));
                        break;

                    case EventSequenceItem.EventActionType.PlayBGMFromContainerId:
                        DrawProp(ref innerRect, property.FindPropertyRelative("customBgmContainer"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmTrackId"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmTimelineOffset"));
                        break;

                    case EventSequenceItem.EventActionType.StopBGMFromContainerId:
                        DrawProp(ref innerRect, property.FindPropertyRelative("customBgmContainer"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmTrackId"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmFadeDuration"));
                        break;

                    case EventSequenceItem.EventActionType.ModifyBGMFromContainerId:
                        DrawProp(ref innerRect, property.FindPropertyRelative("customBgmContainer"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmTrackId"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmFadeDuration"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("bgmParameterOverrides"));
                        break;

                    case EventSequenceItem.EventActionType.ChangeDialogueSequence:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetDialogueCharacter"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetDialogueInteractable"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("newDialogueSequence"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("resetOneTimeUsedFlag"));
                        break;

                    case EventSequenceItem.EventActionType.RunNPCAction:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetDialogueCharacter"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("dialogueAction"));
                        break;

                    case EventSequenceItem.EventActionType.UpdateQuest:
                        DrawProp(ref innerRect, property.FindPropertyRelative("questAction"));
                        break;

                    case EventSequenceItem.EventActionType.ControlTransformer:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetTransformer"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("transformerCommand"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("waitForTransformer"));
                        break;

                    case EventSequenceItem.EventActionType.FireSimpleTrigger:
                        DrawProp(ref innerRect, property.FindPropertyRelative("targetSimpleTrigger"));
                        DrawProp(ref innerRect, property.FindPropertyRelative("resetSimpleTrigger"));
                        break;

                    case EventSequenceItem.EventActionType.InvokeUnityEvent:
                        DrawProp(ref innerRect, property.FindPropertyRelative("customEvent"));
                        break;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private void DrawProp(ref Rect rect, SerializedProperty prop)
        {
            float h = EditorGUI.GetPropertyHeight(prop, true);
            rect.height = h;
            EditorGUI.PropertyField(rect, prop, true);
            rect.y += h + EditorGUIUtility.standardVerticalSpacing;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded)
            {
                return EditorGUIUtility.singleLineHeight;
            }

            float height = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            SerializedProperty actionType = property.FindPropertyRelative("actionType");

            height += AddPropHeight(actionType);
            height += AddPropHeight(property.FindPropertyRelative("preDelay"));
            height += AddPropHeight(property.FindPropertyRelative("postDelay"));
            height += AddPropHeight(property.FindPropertyRelative("startAfterPreviousAction"));

            height += 4; // gap

            int enumIndex = actionType.enumValueIndex;
            EventSequenceItem.EventActionType type = (EventSequenceItem.EventActionType)actionType.enumValueIndex;

            switch (type)
            {
                case EventSequenceItem.EventActionType.EnableObject:
                case EventSequenceItem.EventActionType.DisableObject:
                case EventSequenceItem.EventActionType.ToggleObject:
                case EventSequenceItem.EventActionType.EnableCollider:
                case EventSequenceItem.EventActionType.DisableCollider:
                    height += AddPropHeight(property.FindPropertyRelative("targetObject"));
                    break;

                case EventSequenceItem.EventActionType.ActivateEnemyTriggerMode:
                case EventSequenceItem.EventActionType.DeactivateEnemyTriggerMode:
                    height += AddPropHeight(property.FindPropertyRelative("targetEnemy"));
                    height += AddPropHeight(property.FindPropertyRelative("targetAdvancedEnemy"));
                    break;

                case EventSequenceItem.EventActionType.TeleportObject:
                    height += AddPropHeight(property.FindPropertyRelative("targetObject"));
                    height += AddPropHeight(property.FindPropertyRelative("destinationTarget"));
                    height += AddPropHeight(property.FindPropertyRelative("spawnOffset"));
                    break;

                case EventSequenceItem.EventActionType.MoveObject:
                    height += AddPropHeight(property.FindPropertyRelative("targetObject"));
                    SerializedProperty movePathType = property.FindPropertyRelative("movePathType");
                    height += AddPropHeight(movePathType);
                    height += AddPropHeight(property.FindPropertyRelative(
                        (EventSequenceItem.MovePathType)movePathType.enumValueIndex == EventSequenceItem.MovePathType.PointToPoint
                            ? "moveDestination"
                            : "moveSpline"));
                    height += AddPropHeight(property.FindPropertyRelative("moveSpeed"));
                    height += AddPropHeight(property.FindPropertyRelative("moveSpeedCurve"));
                    break;

                case EventSequenceItem.EventActionType.SpawnObject:
                    height += AddPropHeight(property.FindPropertyRelative("spawnPrefab"));
                    height += AddPropHeight(property.FindPropertyRelative("destinationTarget"));
                    height += AddPropHeight(property.FindPropertyRelative("spawnOffset"));
                    break;

                case EventSequenceItem.EventActionType.ForceOpenDoor:
                case EventSequenceItem.EventActionType.ForceCloseDoor:
                case EventSequenceItem.EventActionType.ForceUnlockDoor:
                case EventSequenceItem.EventActionType.ForceLockDoor:
                    height += AddPropHeight(property.FindPropertyRelative("targetDoor"));
                    break;

                case EventSequenceItem.EventActionType.PlayAudio:
                    height += AddPropHeight(property.FindPropertyRelative("targetEventEmitter"));
                    height += AddPropHeight(property.FindPropertyRelative("customFMODEvent"));
                    height += AddPropHeight(property.FindPropertyRelative("audioVolume"));
                    height += AddPropHeight(property.FindPropertyRelative("audioPitch"));
                    height += AddPropHeight(property.FindPropertyRelative("audioOffset"));
                    break;

                case EventSequenceItem.EventActionType.StopAudio:
                    height += AddPropHeight(property.FindPropertyRelative("targetEventEmitter"));
                    break;

                case EventSequenceItem.EventActionType.PlayAnimation:
                    height += AddPropHeight(property.FindPropertyRelative("targetAnimationObject"));
                    height += AddPropHeight(property.FindPropertyRelative("animationClip"));
                    height += AddPropHeight(property.FindPropertyRelative("animationCrossfade"));
                    height += AddPropHeight(property.FindPropertyRelative("animationUseRootMotion"));
                    height += AddPropHeight(property.FindPropertyRelative("animationStartOffset"));
                    height += AddPropHeight(property.FindPropertyRelative("animationEndOffset"));
                    break;

                case EventSequenceItem.EventActionType.PlayBGMFromContainerId:
                    height += AddPropHeight(property.FindPropertyRelative("customBgmContainer"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmTrackId"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmTimelineOffset"));
                    break;

                case EventSequenceItem.EventActionType.StopBGMFromContainerId:
                    height += AddPropHeight(property.FindPropertyRelative("customBgmContainer"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmTrackId"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmFadeDuration"));
                    break;

                case EventSequenceItem.EventActionType.ModifyBGMFromContainerId:
                    height += AddPropHeight(property.FindPropertyRelative("customBgmContainer"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmTrackId"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmFadeDuration"));
                    height += AddPropHeight(property.FindPropertyRelative("bgmParameterOverrides"));
                    break;

                case EventSequenceItem.EventActionType.ChangeDialogueSequence:
                    height += AddPropHeight(property.FindPropertyRelative("targetDialogueCharacter"));
                    height += AddPropHeight(property.FindPropertyRelative("targetDialogueInteractable"));
                    height += AddPropHeight(property.FindPropertyRelative("newDialogueSequence"));
                    height += AddPropHeight(property.FindPropertyRelative("resetOneTimeUsedFlag"));
                    break;

                case EventSequenceItem.EventActionType.RunNPCAction:
                    height += AddPropHeight(property.FindPropertyRelative("targetDialogueCharacter"));
                    height += AddPropHeight(property.FindPropertyRelative("dialogueAction"));
                    break;

                case EventSequenceItem.EventActionType.UpdateQuest:
                    height += AddPropHeight(property.FindPropertyRelative("questAction"));
                    break;

                case EventSequenceItem.EventActionType.ControlTransformer:
                    height += AddPropHeight(property.FindPropertyRelative("targetTransformer"));
                    height += AddPropHeight(property.FindPropertyRelative("transformerCommand"));
                    height += AddPropHeight(property.FindPropertyRelative("waitForTransformer"));
                    break;

                case EventSequenceItem.EventActionType.FireSimpleTrigger:
                    height += AddPropHeight(property.FindPropertyRelative("targetSimpleTrigger"));
                    height += AddPropHeight(property.FindPropertyRelative("resetSimpleTrigger"));
                    break;

                case EventSequenceItem.EventActionType.InvokeUnityEvent:
                    height += AddPropHeight(property.FindPropertyRelative("customEvent"));
                    break;
            }

            return height;
        }

        private float AddPropHeight(SerializedProperty prop)
        {
            return EditorGUI.GetPropertyHeight(prop, true) + EditorGUIUtility.standardVerticalSpacing;
        }
    }
}
