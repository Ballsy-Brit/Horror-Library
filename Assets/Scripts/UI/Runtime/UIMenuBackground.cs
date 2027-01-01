using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace MyGame.UI
{
    /// <summary>
    /// ONE persistent full-screen layer BEHIND every screen, shown only in menu scenes.
    /// Built in code (no prefab, UXML or config entry). What it shows comes from UIStyleSettings:
    /// SolidColor, Image, Video or LiveScene (draws nothing so your 3D menu scene shows through).
    /// Because it is separate from the screens, Main menu / Settings / Confirm all share the same backdrop.
    /// </summary>
    public sealed class UIMenuBackground : MonoBehaviour
    {
        public static UIMenuBackground Instance { get; private set; }

        UIDocument doc;
        UIStyleSettings style;
        VisualElement layer, dim;
        Image image;
        VideoPlayer player;
        RenderTexture videoRt;
        bool wantVisible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        internal static void Create(Transform host, UIConfig cfg)
        {
            if (Instance != null) return;
            var go = new GameObject("MenuBackground");
            go.SetActive(false);                       // assign PanelSettings before the document builds
            go.transform.SetParent(host, false);
            var d = go.AddComponent<UIDocument>();
            if (cfg.panelSettings != null) d.panelSettings = cfg.panelSettings;
            d.sortingOrder = -1000f;                   // screens use 0, 1, 2...; this stays below all of them
            var bg = go.AddComponent<UIMenuBackground>();
            bg.doc = d;
            bg.style = cfg.style;
            Instance = bg;
            go.SetActive(true);
        }

        internal static void SetVisible(bool visible)
        {
            if (Instance != null) Instance.Show(visible);
        }

        void Show(bool visible)
        {
            wantVisible = visible;
            Refresh();
        }

        void Update()
        {
            if (layer == null && doc != null && doc.rootVisualElement != null) Build();
        }

        void Build()
        {
            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            layer = new VisualElement { name = "MenuBackgroundLayer" };
            Fill(layer);
            image = new Image { name = "MenuBackgroundImage" };
            Fill(image);
            dim = new VisualElement { name = "MenuBackgroundDim" };
            Fill(dim);

            layer.Add(image);
            layer.Add(dim);
            root.Add(layer);
            Refresh();
        }

        static void Fill(VisualElement e)
        {
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
        }

        void Refresh()
        {
            if (layer == null) return;
            layer.style.display = wantVisible ? DisplayStyle.Flex : DisplayStyle.None;

            var s = style;
            if (s != null) UIShaders.Apply(layer, s.menuBackgroundMaterial);   // animated / custom background shader (Unity 6.3+)
            var mode = s != null ? s.backgroundMode : MenuBackgroundMode.SolidColor;
            Color solid = s != null ? s.background : new Color(0.012f, 0.012f, 0.016f, 1f);
            solid.a = 1f;

            // Fall back to the solid colour when the chosen asset is missing.
            if (mode == MenuBackgroundMode.Image && (s == null || s.backgroundImage == null)) mode = MenuBackgroundMode.SolidColor;
            if (mode == MenuBackgroundMode.Video && (s == null || s.backgroundVideo == null)) mode = MenuBackgroundMode.SolidColor;

            switch (mode)
            {
                case MenuBackgroundMode.SolidColor:
                    layer.style.backgroundColor = solid;
                    image.style.display = DisplayStyle.None;
                    StopVideo();
                    break;

                case MenuBackgroundMode.Image:
                    layer.style.backgroundColor = Color.black;
                    image.style.display = DisplayStyle.Flex;
                    image.image = s.backgroundImage;
                    image.scaleMode = Fit(s.imageFit);
                    StopVideo();
                    break;

                case MenuBackgroundMode.Video:
                    layer.style.backgroundColor = Color.black;
                    image.style.display = DisplayStyle.Flex;
                    image.scaleMode = Fit(s.imageFit);
                    if (wantVisible) EnsureVideo(s.backgroundVideo);
                    image.image = videoRt;
                    if (!wantVisible) StopVideo();
                    break;

                case MenuBackgroundMode.LiveScene:
                    layer.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    image.style.display = DisplayStyle.None;
                    StopVideo();
                    break;
            }

            float d = s != null && mode != MenuBackgroundMode.SolidColor ? s.backgroundDim : 0f;
            dim.style.display = d > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            dim.style.backgroundColor = new Color(0f, 0f, 0f, d);
        }

        static ScaleMode Fit(BackgroundFit f)
        {
            return f == BackgroundFit.Contain ? ScaleMode.ScaleToFit
                 : f == BackgroundFit.Stretch ? ScaleMode.StretchToFill
                 : ScaleMode.ScaleAndCrop;
        }

        // ---------- video ----------

        void EnsureVideo(VideoClip clip)
        {
            if (player == null) player = gameObject.AddComponent<VideoPlayer>();
            if (player.clip != clip || videoRt == null)
            {
                player.Stop();
                if (videoRt != null) { videoRt.Release(); Destroy(videoRt); }
                videoRt = new RenderTexture((int)System.Math.Max(16u, clip.width), (int)System.Math.Max(16u, clip.height), 0);
                player.playOnAwake = false;
                player.source = VideoSource.VideoClip;
                player.clip = clip;
                player.isLooping = true;
                player.audioOutputMode = VideoAudioOutputMode.None;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.targetTexture = videoRt;
            }
            if (!player.isPlaying) player.Play();
        }

        void StopVideo()
        {
            if (player != null && player.isPlaying) player.Stop();
        }

        void OnDestroy()
        {
            if (videoRt != null) { videoRt.Release(); Destroy(videoRt); }
            if (Instance == this) Instance = null;
        }

#if UNITY_EDITOR
        void OnEnable() { UIStyleSettings.EditorChanged += OnStyleChanged; }
        void OnDisable() { UIStyleSettings.EditorChanged -= OnStyleChanged; }
        void OnStyleChanged(UIStyleSettings s) { if (s == style) Refresh(); }
#endif
    }
}
