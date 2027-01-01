using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MyGame.AI
{
    /// <summary>
    /// Simple test script to verify if animation clips play on the Animator.
    /// Plays a test clip on Awake.
    /// </summary>
    public class AnimationClipTester : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private AnimationClip testClip;
        [SerializeField] private float clipSpeed = 1f;
        [SerializeField] private bool loopClip = true;

        private PlayableGraph graph;

        private void Awake()
        {
            PlayTestClip();
        }

        private void PlayTestClip()
        {
            if (animator == null)
            {
                Debug.LogError("[AnimationClipTester] Animator not assigned!");
                return;
            }

            if (testClip == null)
            {
                Debug.LogError("[AnimationClipTester] Test Clip not assigned!");
                return;
            }

            graph = PlayableGraph.Create("AnimationClipTester");
            var output = AnimationPlayableOutput.Create(graph, "Animation", animator);

            var clipPlayable = AnimationClipPlayable.Create(graph, testClip);
            clipPlayable.SetSpeed(clipSpeed);
            if (loopClip)
            {
                clipPlayable.Pause();
                clipPlayable.Play();
            }

            output.SetSourcePlayable(clipPlayable);
            graph.Play();

            Debug.Log($"[AnimationClipTester] Playing '{testClip.name}' at speed {clipSpeed}. Loop: {loopClip}");
        }

        private void OnDestroy()
        {
            if (graph.IsValid())
            {
                graph.Destroy();
            }
        }
    }
}
