using UnityEngine;
#if MYGAME_CINEMACHINE
using Unity.Cinemachine;
#endif

namespace MyGame.CameraCinemachine
{
    /// <summary>
    /// Lets PlayerCamera drive a Cinemachine camera instead of the Main Camera, so cutscene and
    /// dialogue cameras can blend in by priority. Assign this object to PlayerCamera > Camera Output.
    /// Compiles without Cinemachine; it just does nothing then.
    /// </summary>
    [DefaultExecutionOrder(50)] // after PlayerCamera, before the Cinemachine Brain
    public class CinemachinePlayerCamera : MonoBehaviour
    {
        [Tooltip("Priority of the player view. Give cutscene cameras a higher one.")]
        [SerializeField] private int priority = 10;

        /// <summary>Set by PlayerCamera every frame.</summary>
        public float FieldOfView { get; set; }

#if MYGAME_CINEMACHINE
        private CinemachineCamera virtualCamera;

        private void OnEnable()
        {
            if (!TryGetComponent(out virtualCamera)) virtualCamera = gameObject.AddComponent<CinemachineCamera>();
            virtualCamera.Priority = priority;

            Camera main = Camera.main;
            if (main != null && !main.TryGetComponent(out CinemachineBrain _)) main.gameObject.AddComponent<CinemachineBrain>();
        }

        private void LateUpdate()
        {
            if (FieldOfView <= 0f) return;
            LensSettings lens = virtualCamera.Lens;
            lens.FieldOfView = FieldOfView;
            lens.NearClipPlane = 0.01f;
            virtualCamera.Lens = lens;
        }
#endif
    }
}
