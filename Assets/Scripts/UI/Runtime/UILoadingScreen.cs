using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>
    /// Drives the Loading screen: a background image or a slideshow of images (cross-fade), a dim layer, and the progress bar.
    /// The screen itself is the 'Loading' entry of the UIConfig (LoadingScreen.uxml). Everything is configured in
    /// UI Style > "11. Game Over & Loading Screen". The images are created from code, so the UXML does not need to change.
    /// </summary>
    public static class UILoadingScreen
    {
        static VisualElement host, slides, fill, dim;
        static Image imgA, imgB;
        static bool frontIsA = true;
        static readonly List<Texture> order = new List<Texture>();
        static int idx;
        static float fadeSeconds;
        static IVisualElementScheduledItem timer, previewTimer;
        static bool warned;

        public static string Id(UIStyleSettings s) => s != null && !string.IsNullOrEmpty(s.loadingScreenId) ? s.loadingScreenId : "Loading";

        // ------------------------------------------------------------------ setup (runs when the screen is created and on every live edit)

        public static void Setup(VisualElement root, UIStyleSettings s)
        {
            if (root == null || s == null) return;
            host = root.Q<VisualElement>("LoadingRoot") ?? root;
            fill = host.Q<VisualElement>("ProgressBar");

            var bar = host.Q<VisualElement>(className: "loading-bar");
            if (bar != null) bar.style.display = s.showLoadingBar ? DisplayStyle.Flex : DisplayStyle.None;

            // Slide layer: absolute, behind everything else (index 0), never blocks clicks.
            slides = host.Q<VisualElement>("LoadingSlides");
            if (slides == null)
            {
                slides = new VisualElement { name = "LoadingSlides", pickingMode = PickingMode.Ignore };
                Fill(slides);
                host.Insert(0, slides);
                imgA = NewImage("LoadingImageA"); imgB = NewImage("LoadingImageB");
                slides.Add(imgA); slides.Add(imgB);
                dim = new VisualElement { name = "LoadingDim", pickingMode = PickingMode.Ignore };
                Fill(dim);
                host.Insert(1, dim);
            }
            else
            {
                imgA = slides.Q<Image>("LoadingImageA"); imgB = slides.Q<Image>("LoadingImageB");
                dim = host.Q<VisualElement>("LoadingDim");
            }

            var mode = s.loadingImageFit == BackgroundFit.Contain ? ScaleMode.ScaleToFit
                     : s.loadingImageFit == BackgroundFit.Stretch ? ScaleMode.StretchToFill : ScaleMode.ScaleAndCrop;
            imgA.scaleMode = mode; imgB.scaleMode = mode;
            fadeSeconds = Mathf.Max(0f, s.loadingFadeSeconds);
            SetFade(imgA); SetFade(imgB);

            order.Clear();
            if (s.loadingImages != null) foreach (var t in s.loadingImages) if (t != null) order.Add(t);
            dim.style.backgroundColor = new Color(0f, 0f, 0f, order.Count > 0 ? s.loadingDim : 0f);

            timer?.Pause(); timer = null;
            Restart(s);
            if (order.Count > 1)
                timer = host.schedule.Execute(Next).Every((long)(Mathf.Max(0.5f, s.loadingSlideSeconds) * 1000f));
        }

        static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
        }

        static Image NewImage(string name)
        {
            var i = new Image { name = name, pickingMode = PickingMode.Ignore };
            Fill(i);
            i.style.opacity = 0f;
            return i;
        }

        static void SetFade(VisualElement e)
        {
            e.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
            e.style.transitionDuration = new List<TimeValue> { new TimeValue(fadeSeconds, TimeUnit.Second) };
        }

        /// <summary>Back to the first slide (random if Shuffle). Called at the start of every load.</summary>
        static void Restart(UIStyleSettings s)
        {
            if (imgA == null) return;
            if (order.Count == 0) { imgA.style.opacity = 0f; imgB.style.opacity = 0f; return; }
            if (s != null && s.loadingShuffle) Shuffle();
            idx = 0;
            frontIsA = true;
            imgA.image = order[0];
            imgA.style.opacity = 1f; imgB.style.opacity = 0f;
            imgA.BringToFront();
        }

        static void Shuffle()
        {
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var t = order[i]; order[i] = order[j]; order[j] = t;
            }
        }

        static void Next()
        {
            if (order.Count < 2 || imgA == null) return;
            idx = (idx + 1) % order.Count;
            var incoming = frontIsA ? imgB : imgA;
            var outgoing = frontIsA ? imgA : imgB;
            incoming.image = order[idx];
            incoming.BringToFront();               // fades in on top of the current picture (no dark dip in between)
            incoming.style.opacity = 1f;
            frontIsA = !frontIsA;
            long ms = (long)(fadeSeconds * 1000f) + 60;
            host.schedule.Execute(() => { if (outgoing != null) outgoing.style.opacity = 0f; }).StartingIn(ms);
        }

        // ------------------------------------------------------------------ used by the scene loader

        /// <summary>Opens the Loading screen. Returns false (and does nothing) when it is switched off or there is no screen with that id.</summary>
        public static bool Begin(out float minSeconds)
        {
            minSeconds = 0f;
            var s = UIManager.Config != null ? UIManager.Config.style : null;
            if (s != null && !s.showLoadingScreen) return false;
            string id = Id(s);
            var root = UIManager.GetRoot(id);
            if (root == null)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning($"[UI] No loading screen: add a screen with id '{id}' to the UIConfig (prefab with a UIDocument using LoadingScreen.uxml) to show one while scenes load.");
                }
                return false;
            }
            if (s != null) Setup(root, s);      // idempotent: reuses the image layers, restarts the slideshow
            Restart(s);
            SetProgress(0f);
            UIManager.Open(id);
            minSeconds = s != null ? Mathf.Max(0f, s.loadingMinSeconds) : 0f;
            return true;
        }

        public static void SetProgress(float p01)
        {
            if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp01(p01) * 100f);
        }

        // ------------------------------------------------------------------ preview (Play mode, from the UI Style inspector)

        public static void Preview(bool on)
        {
            var s = UIManager.Config != null ? UIManager.Config.style : null;
            string id = Id(s);
            var root = UIManager.GetRoot(id);
            previewTimer?.Pause(); previewTimer = null;
            if (root == null)
            {
                Debug.LogWarning($"[UI] Loading preview: there is no screen '{id}'. Press Play first, and make sure the UIConfig has a screen with that id.");
                return;
            }
            if (!on) { UIManager.Close(id); SetProgress(0f); return; }
            Setup(root, s);
            UIManager.Open(id);
            previewTimer = host.schedule.Execute(() => SetProgress(Mathf.PingPong(Time.unscaledTime * 0.25f, 1f))).Every(30);
        }
    }
}
