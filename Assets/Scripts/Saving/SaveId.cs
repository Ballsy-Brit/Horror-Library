using System;
using System.Text;
using UnityEngine;

namespace MyGame.Saving
{
    /// <summary>
    /// A stable unique id for a scene object, so its saved state can be found again after loading.
    /// Auto-filled in the editor (and re-generated if you duplicate the object). Prefab ASSETS stay empty on purpose:
    /// every placed instance gets its own id.
    /// Objects without this component still work: they fall back to an id built from scene + hierarchy path
    /// (fine until you rename or move them). Add the component, or run Practice3D > Saving > Add SaveId..., to be safe.
    /// </summary>
    [DisallowMultipleComponent]
    public class SaveId : MonoBehaviour
    {
        [SerializeField] string id;
        [NonSerialized] string runtimeFallback;

        public string Id
        {
            get
            {
                if (!string.IsNullOrEmpty(id)) return id;
                if (runtimeFallback == null)
                {
                    runtimeFallback = PathId(gameObject);
                    Debug.LogWarning($"[Save] '{name}' has a SaveId with no id yet; using '{runtimeFallback}'. Select it in the editor once to generate one.", this);
                }
                return runtimeFallback;
            }
        }

        /// <summary>The id of this object: from its SaveId component, or built from its scene + hierarchy path.</summary>
        public static string For(Component c)
        {
            var s = c.GetComponent<SaveId>();
            return s != null ? s.Id : PathId(c.gameObject);
        }

        static string PathId(GameObject go)
        {
            var sb = new StringBuilder();
            for (var t = go.transform; t != null; t = t.parent)
            {
                sb.Insert(0, "/" + t.name + "#" + t.GetSiblingIndex());
            }
            return go.scene.name + sb;
        }

#if UNITY_EDITOR
        void Reset() { Assign(true); }

        // Kept deliberately cheap: it runs on every scene load / domain reload, so it must never search the scene.
        // Duplicated objects are fixed by  Tools > Saving > Add SaveId...  (it also regenerates duplicate ids).
        void OnValidate()
        {
            if (Application.isPlaying || !string.IsNullOrEmpty(id)) return;
            Assign(false);
        }

        public void Regenerate() { Assign(true); }
        public string RawId => id;

        void Assign(bool force)
        {
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return;
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.IsPartOfPrefabContents(gameObject)) return;

            if (force || string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString("N");
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }
#endif
    }
}
