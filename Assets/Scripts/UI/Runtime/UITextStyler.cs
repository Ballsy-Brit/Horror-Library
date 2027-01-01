using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>
    /// Applies the Text settings of the UI Style (screen titles, subtitles, hints) and the per-area text looks
    /// (see UIAreaStyler) to a screen. It writes INLINE styles, so changes show instantly while you edit in play mode
    /// (no USS re-import). A value left on Default restores whatever the UXML / USS had before, so it is safe to
    /// call again and again. Nothing is ever stored in element.userData (your own scripts may use it).
    /// </summary>
    internal static class UITextStyler
    {
        /// <summary>What an element looked like before we touched it, so Default restores it exactly (including UXML inline styles).</summary>
        sealed class Memory
        {
            public VisualElement originalParent;
            public VisualElement previousSibling;
            public string originalText;
            public bool textOverridden;
            public StyleEnum<TextAnchor> align;
            public StyleLength fontSize, letter, padL, padR, padT, padB, marT, marB, maxW;
            public StyleEnum<DisplayStyle> display;
        }

        static readonly ConditionalWeakTable<VisualElement, Memory> memory = new ConditionalWeakTable<VisualElement, Memory>();

        static Memory Mem(VisualElement el)
        {
            if (memory.TryGetValue(el, out var m)) return m;
            m = new Memory { originalParent = el.parent };
            if (el.parent != null)
            {
                int i = el.parent.IndexOf(el);
                if (i > 0) m.previousSibling = el.parent[i - 1];
            }
            if (el is TextElement te) m.originalText = te.text;
            var st = el.style;
            m.align = st.unityTextAlign; m.fontSize = st.fontSize; m.letter = st.letterSpacing;
            m.padL = st.paddingLeft; m.padR = st.paddingRight; m.padT = st.paddingTop; m.padB = st.paddingBottom;
            m.marT = st.marginTop; m.marB = st.marginBottom; m.maxW = st.maxWidth; m.display = st.display;
            memory.Add(el, m);
            return m;
        }

        public static void Apply(string screenId, VisualElement root, UIStyleSettings s)
        {
            if (s == null || root == null) return;
            bool main = screenId == "MainMenu";
            ScreenTextEntry e = Find(s, screenId);

            // ---- title
            var title = FindTitle(root);
            if (title != null)
            {
                if (!main) SetText(title, e != null ? e.titleText : null);   // main menu title text = UIStyleSettings.titleText
                var look = e != null && e.titleLook != null && e.titleLook.enabled ? e.titleLook.style : s.screenTitleStyle;
                Look(title, look, main, !main);
            }

            // ---- hint first, then subtitle: when both sit at the top the subtitle ends up first
            var hint = root.Q<Label>("Hint");
            if (hint != null)
            {
                bool show = Visible(e != null ? e.hint : LineVisibility.UseGlobal, s.showHint);
                SetText(hint, main ? null : (e != null ? e.hintText : null));
                var look = e != null && e.hintLook != null && e.hintLook.enabled ? e.hintLook.style : s.hintStyle;
                ApplyLine(hint, title, look, show, main);
            }

            var sub = root.Q<Label>("Subtitle");
            if (sub != null)
            {
                bool show = Visible(e != null ? e.subtitle : LineVisibility.UseGlobal, s.showSubtitle);
                SetText(sub, e != null ? e.subtitleText : null);
                var look = e != null && e.subtitleLook != null && e.subtitleLook.enabled ? e.subtitleLook.style : s.subtitleStyle;
                ApplyLine(sub, title, look, show, false);
            }
        }

        // ------------------------------------------------------------------ shared helpers (also used by UIAreaStyler)

        /// <summary>Align / size / letter spacing / indent / spacing. Every field left on its "keep" value restores the original.</summary>
        internal static void Look(VisualElement el, TextStyleSettings t, bool upper, bool allowSize)
        {
            if (el == null) return;
            var m = Mem(el);
            if (t == null) t = new TextStyleSettings();
            el.style.unityTextAlign = t.align == TextAlignOption.Default ? m.align : Align(t.align, upper);
            el.style.fontSize = allowSize && t.size > 0 ? new StyleLength(t.size) : m.fontSize;
            el.style.letterSpacing = t.letterSpacing >= 0f ? new StyleLength(t.letterSpacing) : m.letter;
            el.style.paddingLeft = t.indentLeft > 0 ? new StyleLength(t.indentLeft) : m.padL;
            el.style.paddingRight = t.indentRight > 0 ? new StyleLength(t.indentRight) : m.padR;
            el.style.marginTop = t.spaceAbove >= 0 ? new StyleLength(t.spaceAbove) : m.marT;
            el.style.marginBottom = t.spaceBelow >= 0 ? new StyleLength(t.spaceBelow) : m.marB;
        }

        /// <summary>Vertical margin of a row (-1 = keep).</summary>
        internal static void Spacing(VisualElement el, int space)
        {
            if (el == null) return;
            var m = Mem(el);
            el.style.marginTop = space >= 0 ? new StyleLength(space) : m.marT;
            el.style.marginBottom = space >= 0 ? new StyleLength(space) : m.marB;
        }

        /// <summary>Inner padding on all sides (-1 = keep) and a maximum width (0 = keep).</summary>
        internal static void Box(VisualElement el, int padding, int maxWidth)
        {
            if (el == null) return;
            var m = Mem(el);
            el.style.paddingLeft = padding >= 0 ? new StyleLength(padding) : m.padL;
            el.style.paddingRight = padding >= 0 ? new StyleLength(padding) : m.padR;
            el.style.paddingTop = padding >= 0 ? new StyleLength(padding) : m.padT;
            el.style.paddingBottom = padding >= 0 ? new StyleLength(padding) : m.padB;
            el.style.maxWidth = maxWidth > 0 ? new StyleLength(maxWidth) : m.maxW;
        }

        // ------------------------------------------------------------------ title / lines

        static ScreenTextEntry Find(UIStyleSettings s, string id)
        {
            if (s.screenText == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < s.screenText.Count; i++)
                if (s.screenText[i] != null && string.Equals(s.screenText[i].screenId, id, System.StringComparison.Ordinal)) return s.screenText[i];
            return null;
        }

        static bool Visible(LineVisibility v, bool global)
        {
            return v == LineVisibility.Show || (v == LineVisibility.UseGlobal && global);
        }

        /// <summary>The screen title: the Label named 'Title', or (Loading / Game Over) the first unnamed Label with the class 'title'.</summary>
        static Label FindTitle(VisualElement root)
        {
            var t = root.Q<Label>("Title");
            if (t != null) return t;
            foreach (var l in root.Query<Label>(className: "title").ToList())
                if (string.IsNullOrEmpty(l.name)) return l;   // named ones (ItemInfoTitle, EntryTitle...) are content, not the screen title
            return null;
        }

        static void SetText(Label l, string text)
        {
            var m = Mem(l);
            if (!string.IsNullOrEmpty(text)) { l.text = text; m.textOverridden = true; }
            else if (m.textOverridden) { l.text = m.originalText ?? ""; m.textOverridden = false; }   // override removed: back to the UXML text
        }

        static void ApplyLine(Label l, VisualElement title, LineStyleSettings look, bool show, bool keepTaglineLogic)
        {
            var m = Mem(l);
            // The main menu hint is driven by the Tagline (empty = hidden), so there we only ever HIDE, never force-show.
            if (!show) l.style.display = DisplayStyle.None;
            else if (!keepTaglineLogic) l.style.display = m.display;

            Look(l, look, false, true);
            Place(l, look != null ? look.placement : LinePlacement.Default, title);
        }

        static StyleEnum<TextAnchor> Align(TextAlignOption a, bool upper)
        {
            switch (a)
            {
                case TextAlignOption.Left:   return upper ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
                case TextAlignOption.Center: return upper ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter;
                default:                     return upper ? TextAnchor.UpperRight : TextAnchor.MiddleRight;
            }
        }

        static void Place(Label l, LinePlacement p, VisualElement title)
        {
            var m = Mem(l);
            var parent = m.originalParent;
            if (parent == null) return;

            if (p == LinePlacement.Default)
            {
                // Put it back right after the element that was in front of it originally.
                if (l.parent == parent && IsBack(l, m)) return;
                l.RemoveFromHierarchy();
                int at = m.previousSibling != null && m.previousSibling.parent == parent ? parent.IndexOf(m.previousSibling) + 1 : 0;
                parent.Insert(Mathf.Clamp(at, 0, parent.childCount), l);
                return;
            }

            l.RemoveFromHierarchy();
            if (p == LinePlacement.Bottom) { parent.Add(l); return; }

            // Top: directly under the title (and the logo, if the screen has one).
            int idx = 0;
            if (title != null && title.parent == parent) idx = parent.IndexOf(title) + 1;
            var logo = parent.Q<VisualElement>("TitleLogo");
            if (logo != null && logo.parent == parent) idx = Mathf.Max(idx, parent.IndexOf(logo) + 1);
            parent.Insert(Mathf.Clamp(idx, 0, parent.childCount), l);
        }

        static bool IsBack(Label l, Memory m)
        {
            var parent = l.parent;
            int i = parent.IndexOf(l);
            if (m.previousSibling == null) return i == 0;
            return i > 0 && parent[i - 1] == m.previousSibling;
        }
    }

    /// <summary>
    /// For scripts that set a screen title from code (e.g. the Save/Load screen: SAVE GAME / LOAD GAME).
    /// Use: title.text = UIText.Title("SaveLoad", "LOAD GAME");  -> returns the text from UI Style > Text per screen when set, otherwise the fallback.
    /// </summary>
    public static class UIText
    {
        public static string Title(string screenId, string fallback)
        {
            var s = UIManager.Config != null ? UIManager.Config.style : null;
            if (s == null || s.screenText == null) return fallback;
            for (int i = 0; i < s.screenText.Count; i++)
            {
                var e = s.screenText[i];
                if (e != null && string.Equals(e.screenId, screenId, System.StringComparison.Ordinal) && !string.IsNullOrEmpty(e.titleText)) return e.titleText;
            }
            return fallback;
        }
    }
}
