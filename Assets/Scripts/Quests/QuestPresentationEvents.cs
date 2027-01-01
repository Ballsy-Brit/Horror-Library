#if !UNITY_EDITOR_ONLY_COMPILATION
using System;

namespace MyGame.Quests
{
    public static class QuestPresentationEvents
    {
        public static event Action<QuestIntroduction> IntroductionRequested;

        public static void RequestIntroduction(QuestIntroduction introduction)
        {
            if (introduction != null) IntroductionRequested?.Invoke(introduction);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IntroductionRequested = null;
    }
}
#endif
