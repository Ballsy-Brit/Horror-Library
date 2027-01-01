using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>Applies the non-USS parts of UIStyleSettings (title text/logo/tagline) and the optional shader materials when a screen is created.</summary>
    internal static class UIStyleApplier
    {
        public static void Apply(string screenId, VisualElement root, UIStyleSettings s)
        {
            if (s == null || root == null) return;
            if (screenId == "MainMenu") ApplyMainMenu(root, s);
            UITextStyler.Apply(screenId, root, s);     // titles / subtitles / hints: text, look, position
            UIAreaStyler.Apply(root, s);               // screen-specific areas (settings rows, journal, inventory, map...)
            if (screenId == UILoadingScreen.Id(s)) UILoadingScreen.Setup(root, s);   // loading images / slideshow / bar
            UIShaders.ApplyStyle(screenId, root, s);   // optional UI Shader Graph materials (Unity 6.3+)
        }

        static void ApplyMainMenu(VisualElement root, UIStyleSettings s)
        {
            var title = root.Q<Label>("Title");
            var logo = root.Q<VisualElement>("TitleLogo");
            bool useLogo = s.titleSprite != null && logo != null;

            if (logo != null)
            {
                logo.style.display = useLogo ? DisplayStyle.Flex : DisplayStyle.None;
                if (useLogo)
                {
                    Rect r = s.titleSprite.rect;
                    float aspect = r.height > 0f ? r.width / r.height : 1f;
                    logo.style.backgroundImage = new StyleBackground(s.titleSprite);
                    logo.style.height = s.logoHeight;
                    logo.style.width = s.logoHeight * aspect;
                }
            }

            if (title != null)
            {
                title.style.display = useLogo ? DisplayStyle.None : DisplayStyle.Flex;
                if (!useLogo && !string.IsNullOrEmpty(s.titleText)) title.text = s.titleText;
            }

            var hint = root.Q<Label>("Hint");
            if (hint != null)
            {
                hint.text = s.tagline ?? "";
                hint.style.display = string.IsNullOrEmpty(s.tagline) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }
    }
}
