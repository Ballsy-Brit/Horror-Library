using System.Collections.Generic;
using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// A shared data container allowing the Director, AI, and systems to share state without direct coupling.
    /// Can be used as a global shared board or a local per-enemy board.
    /// </summary>
    public class EnemyBlackboard : MonoBehaviour
    {
        private Dictionary<string, object> data = new Dictionary<string, object>();

        public void SetData<T>(string key, T value)
        {
            data[key] = value;
        }

        public T GetData<T>(string key, T defaultValue = default)
        {
            if (data.TryGetValue(key, out object value))
            {
                if (value is T typedValue)
                {
                    return typedValue;
                }
            }
            return defaultValue;
        }

        public bool HasKey(string key)
        {
            return data.ContainsKey(key);
        }

        public void RemoveData(string key)
        {
            if (data.ContainsKey(key))
            {
                data.Remove(key);
            }
        }
    }
}