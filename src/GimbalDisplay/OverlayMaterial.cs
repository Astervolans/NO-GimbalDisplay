using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GimbalDisplay
{
    /// <summary>
    /// Material for the HUD lines on the ScreenSpaceOverlay canvas.
    ///
    /// The overlay canvas is composited after all cameras, so neither the game's separate cockpit
    /// camera nor the airframe can occlude the lines. "Hidden/Internal-Colored" is used because it
    /// honours the blend / depth state properties directly; it is configured for additive blending
    /// (One / One). A UI/Default template is only used as a last-resort fallback (alpha, not additive).
    /// </summary>
    internal static class OverlayMaterial
    {
        private static Material _template;
        private static string _shaderName = "<none>";
        private static float _nextProbe;
        private static bool _warned;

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

            return new Material(_template)
            {
                name = "GimbalDisplay.Overlay",
                hideFlags = HideFlags.HideAndDontSave,
            };
        }

        private static void EnsureTemplate()
        {
            if (_template != null) return;
            if (Time.realtimeSinceStartup < _nextProbe) return;
            _nextProbe = Time.realtimeSinceStartup + 5f;

            Shader shader = null;
            try
            {
                shader = Shader.Find("Hidden/Internal-Colored");
            }
            catch (Exception)
            {
                shader = null;
            }

            if (shader != null)
            {
                var material = new Material(shader)
                {
                    name = "GimbalDisplay.OverlayTemplate",
                    hideFlags = HideFlags.HideAndDontSave,
                };

                // Additive: One / One.
                if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.One);
                if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.One);
                if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
                if (material.HasProperty("_ZTest")) material.SetFloat("_ZTest", (float)CompareFunction.Always);
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
                if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);

                _template = material;
                _shaderName = "Hidden/Internal-Colored (additive)";
                Plugin.Log.LogInfo("Overlay shader: " + _shaderName);
                return;
            }

            Shader ui = null;
            try
            {
                ui = Shader.Find("UI/Default");
            }
            catch (Exception)
            {
                ui = null;
            }

            if (ui != null)
            {
                var material = new Material(ui)
                {
                    name = "GimbalDisplay.OverlayTemplate",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);

                _template = material;
                _shaderName = "UI/Default (alpha fallback)";
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Log.LogWarning("Hidden/Internal-Colored unavailable; additive blending may "
                                          + "not be available, using " + _shaderName + ".");
                }

                return;
            }

            if (!_warned)
            {
                _warned = true;
                Plugin.Log.LogWarning("No overlay shader found yet; retrying.");
            }
        }
    }
}
