using UnityEngine;
using System.Collections;

namespace MyGame.Events
{
    /// <summary>
    /// Small utility MonoBehaviour used to run coroutines from non-MonoBehaviour classes (EventSequenceItem).
    /// Created on demand and persists across scenes for the duration of editor/runtime session.
    /// </summary>
    public class SequenceCoroutineRunner : MonoBehaviour
    {
        private static SequenceCoroutineRunner _instance;
        public static SequenceCoroutineRunner Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("_SequenceCoroutineRunner");
                    GameObject.DontDestroyOnLoad(go);
                    _instance = go.AddComponent<SequenceCoroutineRunner>();
                }
                return _instance;
            }
        }
    }
}
