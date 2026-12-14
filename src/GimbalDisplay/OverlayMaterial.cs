using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// Material for the ScreenSpaceOverlay HUD.
    ///
    /// Overlay canvases are composited by the UI system outside the render pipeline, so:
    /// - the game's MSAA never applies (the line edges are anti-aliased by vertex gradients in
    ///   <see cref="ScreenLinesGraphic"/> instead),
    /// - per-material blend states cannot be switched at runtime (verified in game: Alpha / Screen /
    ///   Additive screenshots were pixel-identical), so the overlay always uses UI/Default with
    ///   normal alpha blending. Opacity is applied through the vertex colours.
    /// </summary>
    internal static class OverlayMaterial
    {
        private static Material _template;
        private static string _shaderName = "<none>";

        public static string ShaderName
        {
            get
            {
                EnsureTemplate();
                return _shaderName;
            }
        }

        public static Material Create()
        {
            EnsureTemplate();
            if (_template == null) return null;

            var material = new Material(_template)
            {
                name = "GimbalDisplay.Overlay",
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3000,
            };

            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            return material;
        }

        private static void EnsureTemplate()
        {
            if (_template != null) return;

            Shader shader = null;
            try
            {
                shader = Shader.Find("UI/Default");
            }
            catch (System.Exception)
            {
                shader = null;
            }

            if (shader == null)
            {
                try
                {
                    shader = Shader.Find("Sprites/Default");
                }
                catch (System.Exception)
                {
                    shader = null;
                }
            }

            if (shader == null) return;

            _shaderName = shader.name;
            _template = new Material(shader)
            {
                name = "GimbalDisplay.OverlayTemplate",
                hideFlags = HideFlags.HideAndDontSave,
            };
            Plugin.Log.LogInfo("Overlay shader: " + _shaderName + " (overlay canvas, alpha blending)");
        }
    }
}
