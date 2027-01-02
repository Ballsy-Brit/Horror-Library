using UnityEngine;

namespace MyGame.UI
{
    /// <summary>Tools show the name of whichever project they are opened in (Project Settings > Player > Product Name).</summary>
    public static class ProjectInfo
    {
        public static string Name => Application.productName;
        public static string Title(string tool) => $"{tool} - {Application.productName}";
    }
}
