#if !UNITY_EDITOR_ONLY_COMPILATION
using FMODUnity;
using UnityEngine;

namespace MyGame.Quests
{
    [CreateAssetMenu(fileName = "Introduction_New", menuName = "Practice3D/Quests/Introduction")]
    public class QuestIntroduction : ScriptableObject
    {
        [SerializeField] private string title;
        [SerializeField, TextArea(2, 5)] private string message;
        [SerializeField, Min(0f)] private float transitionInDuration = 0.6f;
        [SerializeField, Min(0f)] private float displayDuration = 3f;
        [SerializeField, Min(0f)] private float transitionToNotificationDuration = 0.6f;
        [SerializeField, Min(0f)] private float notificationDuration = 4f;
        [SerializeField, Min(1f)] private float titleTextSize = 48f;
        [SerializeField, Min(1f)] private float messageTextSize = 24f;
        [SerializeField] private EventReference audioEvent;

        public string Title => title;
        public string Message => message;
        public float TransitionInDuration => transitionInDuration;
        public float DisplayDuration => displayDuration;
        public float TransitionToNotificationDuration => transitionToNotificationDuration;
        public float NotificationDuration => notificationDuration;
        public float TitleTextSize => titleTextSize;
        public float MessageTextSize => messageTextSize;
        public EventReference AudioEvent => audioEvent;
    }
}
#endif
