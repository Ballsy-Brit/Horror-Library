using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>
    /// Shader / material support for the UI (UI Toolkit "UI Shader Graph", Unity 6.3+ with URP).
    /// Slots live in UI Style (Shaders section). You can also call these from your own code:
    ///     UIShaders.Apply(someElement, myMaterial);
    /// A material affects the element AND all its children. On Unity versions older than 6.3 nothing is applied
    /// (a single warning is logged), so the rest of the UI keeps working.
    /// </summary>
    public static class UIShaders
    {
        static bool warned;

        /// <summary>True when this Unity version can put a material on a VisualElement (6.3+).</summary>
        public static bool IsSupported
        {
            get
            {
#if UNITY_6000_3_OR_NEWER
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Puts a material on one element. A null material is ignored (existing materials are never cleared).</summary>
        public static void Apply(VisualElement element, Material material)
        {
            if (element == null || material == null) return;
#if UNITY_6000_3_OR_NEWER
            element.style.unityMaterial = new StyleMaterialDefinition(material);
#else
            if (!warned)
            {
                warned = true;
                Debug.LogWarning("[UI] Shader materials on UI Toolkit elements need Unity 6.3 or newer (URP). The material slots are ignored in this Unity version.");
            }
#endif
        }

        /// <summary>Puts a material on every element of a screen that has this USS class.</summary>
        public static void ApplyToClass(VisualElement root, string className, Material material)
        {
            if (root == null || material == null || string.IsNullOrWhiteSpace(className)) return;
            root.Query<VisualElement>(className: className.Trim()).ForEach(e => Apply(e, material));
        }

        /// <summary>Puts a material on every element of a screen that has this UXML Name.</summary>
        public static void ApplyToName(VisualElement root, string elementName, Material material)
        {
            if (root == null || material == null || string.IsNullOrWhiteSpace(elementName)) return;
            root.Query<VisualElement>(name: elementName.Trim()).ForEach(e => Apply(e, material));
        }

        /// <summary>Applies every material slot and binding of the UI Style asset to one screen.</summary>
        internal static void ApplyStyle(string screenId, VisualElement root, UIStyleSettings s)
        {
            if (root == null || s == null) return;

            ApplyToClass(root, "menu-panel", s.panelMaterial);
            ApplyToClass(root, "panel-large", s.panelMaterial);
            ApplyToClass(root, "gameover-panel", s.panelMaterial);
            ApplyToClass(root, "button", s.buttonMaterial);
            ApplyToName(root, "Title", s.titleMaterial);
            ApplyToName(root, "TitleLogo", s.titleMaterial);

            if (s.shaderBindings == null) return;
            foreach (var b in s.shaderBindings)
            {
                if (b == null || b.material == null || string.IsNullOrWhiteSpace(b.target)) continue;
                if (!string.IsNullOrWhiteSpace(b.onlyScreenId) && b.onlyScreenId.Trim() != screenId) continue;
                if (b.targetType == ShaderTargetType.UssClass) ApplyToClass(root, b.target, b.material);
                else ApplyToName(root, b.target, b.material);
            }
        }
    }
}
