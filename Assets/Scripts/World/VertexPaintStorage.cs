using System;
using UnityEngine;

namespace MyGame.World
{
    /// <summary>
    /// Keeps the vertex paint of one object and shows it on a temporary copy of its mesh.
    /// Paint is saved as one compact text value. Unpainted objects save nothing.
    /// Channels: R, G, B, A (meaning is up to your shader). Paint it with Tools > Vertex Paint Tool.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public class VertexPaintStorage : MonoBehaviour
    {
        [SerializeField, HideInInspector] Mesh sourceMesh;
        [SerializeField, HideInInspector] string paint = "";
        [SerializeField, HideInInspector] Color[] colors; // old format, converted on load

        MeshFilter filter;
        Mesh working;
        Color32[] live;

        public Mesh SourceMesh => sourceMesh;
        public Mesh WorkingMesh => working;
        public Color32[] Colors => live;
        public bool Ready => working != null && live != null;
        public int SavedCharacters => paint != null ? paint.Length : 0;

        /// <summary>The colors painting starts from: the mesh's own, or black if it has none (or plain white).</summary>
        public static Color32[] StartColors(Mesh mesh)
        {
            Color32[] own = mesh.colors32;
            if (own.Length == mesh.vertexCount)
                foreach (Color32 c in own)
                    if (c.r != 255 || c.g != 255 || c.b != 255 || c.a != 255) return own;
            return new Color32[mesh.vertexCount];
        }

        /// <summary>Shows the current Colors on screen without saving them.</summary>
        public void Show()
        {
            if (Ready) working.colors32 = live;
        }

        /// <summary>Writes Colors into the saved value.</summary>
        public void Commit()
        {
            if (live == null) return;
            var bytes = new byte[live.Length * 4];
            for (int i = 0; i < live.Length; i++)
            {
                bytes[i * 4] = live[i].r; bytes[i * 4 + 1] = live[i].g;
                bytes[i * 4 + 2] = live[i].b; bytes[i * 4 + 3] = live[i].a;
            }
            // Nothing differs from the mesh itself: save nothing.
            bool unchanged = true;
            Color32[] start = StartColors(sourceMesh);
            for (int i = 0; unchanged && i < live.Length; i++)
                unchanged = i < start.Length && live[i].r == start[i].r && live[i].g == start[i].g
                    && live[i].b == start[i].b && live[i].a == start[i].a;

            paint = unchanged ? "" : Convert.ToBase64String(bytes);
            colors = null;
            Show();
        }

        /// <summary>Switches to a mesh that already contains the paint, so nothing needs saving here.</summary>
        public void UseBakedMesh(Mesh mesh)
        {
            sourceMesh = mesh;
            paint = "";
            colors = null;
            Rebuild();
        }

        /// <summary>Reads the saved value again (after Undo, for example).</summary>
        public void Reload()
        {
            if (sourceMesh == null || working == null) { Rebuild(); return; }
            live = Load(sourceMesh);
            Show();
        }

        Color32[] Load(Mesh mesh)
        {
            var result = StartColors(mesh);
            if (!string.IsNullOrEmpty(paint))
            {
                byte[] b = Convert.FromBase64String(paint);
                for (int i = 0; i < result.Length && i * 4 + 3 < b.Length; i++)
                    result[i] = new Color32(b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]);
            }
            else if (colors != null)
            {
                for (int i = 0; i < result.Length && i < colors.Length; i++) result[i] = colors[i];
            }
            return result;
        }

        static bool IsTemporary(Mesh m) => (m.hideFlags & HideFlags.DontSave) != 0;

        void OnEnable()
        {
            filter = GetComponent<MeshFilter>();
            Rebuild();
        }

        void Rebuild()
        {
            if (filter == null) filter = GetComponent<MeshFilter>();
            if (sourceMesh == null && filter.sharedMesh != null && !IsTemporary(filter.sharedMesh))
                sourceMesh = filter.sharedMesh;
            if (sourceMesh == null || sourceMesh.vertexCount == 0) return;

            DestroyWorking();
            working = Instantiate(sourceMesh);
            working.name = sourceMesh.name + " (Paint)";
            working.hideFlags = HideFlags.HideAndDontSave;
            live = Load(sourceMesh);

            // Convert the old, bulky format. Save the scene to keep the smaller version.
            if (colors != null && colors.Length > 0)
            {
                Commit();
    #if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEditor.EditorUtility.SetDirty(this);
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
                }
    #endif
            }

            working.colors32 = live;
            filter.sharedMesh = working;
        }

    #if UNITY_EDITOR
        // ProBuilder and other editor tools can replace or rebuild the mesh. Follow them.
        void LateUpdate()
        {
            if (Application.isPlaying || filter == null || filter.sharedMesh == null) return;
            Mesh current = filter.sharedMesh;
            if (current == working)
            {
                if (live != null && working.vertexCount != live.Length)
                {
                    Array.Resize(ref live, working.vertexCount);
                    Show();
                }
            }
            else if (!IsTemporary(current))
            {
                sourceMesh = current;
                Rebuild();
            }
        }
    #endif

        void OnDisable()
        {
            if (filter != null && filter.sharedMesh == working && sourceMesh != null)
                filter.sharedMesh = sourceMesh;
            DestroyWorking();
        }

        void DestroyWorking()
        {
            if (working == null) return;
            if (Application.isPlaying) Destroy(working);
            else DestroyImmediate(working);
            working = null;
        }
    }
}
