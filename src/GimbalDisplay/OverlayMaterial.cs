using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GimbalDisplay
{
    /// <summary>
    /// Creates the transparent, unlit materials used by the HUD overlay.
    ///
    /// The overlay is drawn with <c>Graphics.DrawMesh</c> into the game camera's pipeline, so the
    /// game's MSAA / post-processing applies to it. Only URP shaders can be used for that; the
    /// blend factors are set through the URP material properties (<c>_SrcBlend/_DstBlend</c>),
    /// which is what enables Screen / Additive modes.
    /// </summary>
    internal static class OverlayMaterial
    {
        public const int BlendAlpha = 0;
        public const int BlendScreen = 1;
        public const int BlendAdditive = 2;

        private static Shader _shader;
        private static string _shaderName = "<none>";
        private static bool _supportsBlend;
        private static float _nextProbe;
        private static bool _warned;

        public static string ShaderName
        {
            get
            {
                Probe();
                return _shaderName;
            }
        }

        /// <summary>True when the chosen shader honours runtime blend factors (Screen/Additive).</summary>
        public static bool SupportsBlend
        {
            get
            {
                Probe();
                return _supportsBlend;
            }
        }

        public static Material Create(Color color, int blend)
        {
            if (SharedShader == null) return null;

            var material = new Material(_shader)
            {
                name = "GimbalDisplay.Overlay",
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3990,
            };

            if (_supportsBlend)
            {
                float src;
                float dst;
                switch (blend)
                {
                    case BlendScreen:
                        // 1 - (1-src)(1-dst) with a premultiplied source.
                        src = (float)BlendMode.OneMinusDstColor;
                        dst = (float)BlendMode.One;
                        break;
                    case BlendAdditive:
                        src = (float)BlendMode.One;
                        dst = (float)BlendMode.One;
                        break;
                    default:
                        src = (float)BlendMode.SrcAlpha;
                        dst = (float)BlendMode.OneMinusSrcAlpha;
                        break;
                }

                SetFloat(material, "_Surface", 1f);   // transparent
                SetFloat(material, "_Blend", blend == BlendAdditive ? 2f : (blend == BlendScreen ? 3f : 0f));
                SetFloat(material, "_SrcBlend", src);
                SetFloat(material, "_DstBlend", dst);
                SetFloat(material, "_SrcBlendAlpha", 1f);
                SetFloat(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (blend == BlendAdditive) material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                else material.EnableKeyword("_ALPHABLEND_ON");
            }

            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_Cull", (float)CullMode.Off);
            SetFloat(material, "_AlphaClip", 0f);
            SetOverrideColor(material, "_BaseColor", color);
            SetOverrideColor(material, "_Color", color);
            SetOverrideColor(material, "_TintColor", color);
            material.SetOverrideTag("RenderType", "Transparent");
            return material;
        }

        public static void Recolor(Material material, Color color)
        {
            if (material == null) return;
            SetOverrideColor(material, "_BaseColor", color);
            SetOverrideColor(material, "_Color", color);
            SetOverrideColor(material, "_TintColor", color);
        }

        private static void Probe()
        {
            if (_shader != null) return;
            if (Time.realtimeSinceStartup < _nextProbe) return;
            // URP shaders may not be loaded during plugin Awake; retry until they are.
            _nextProbe = Time.realtimeSinceStartup + 5f;

            string[] candidates =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Universal Render Pipeline/Unlit",
                "Universal Render Pipeline/2D/Sprite-Unlit-Default",
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                Shader shader = null;
                try
                {
                    shader = Shader.Find(candidates[i]);
                }
                catch (Exception)
                {
                    shader = null;
                }

                if (shader == null) continue;

                _shader = shader;
                _shaderName = candidates[i];
                _supportsBlend = true;
                Plugin.Log.LogInfo("Overlay shader: " + candidates[i]);
                return;
            }

            // Fallbacks: these render on UGUI but cannot switch blend mode at runtime.
            string[] fallbacks = { "Sprites/Default", "UI/Default" };
            for (int i = 0; i < fallbacks.Length; i++)
            {
                Shader shader = null;
                try
                {
                    shader = Shader.Find(fallbacks[i]);
                }
                catch (Exception)
                {
                    shader = null;
                }

                if (shader == null) continue;

                _shader = shader;
                _shaderName = fallbacks[i];
                _supportsBlend = false;
                Plugin.Log.LogWarning("No URP unlit shader found; overlay uses " + fallbacks[i]
                                      + " (Screen / Additive blending unavailable).");
                return;
            }

            if (_warned) return;
            _warned = true;
            Plugin.Log.LogWarning("No usable unlit shader found yet; the HUD overlay keeps retrying.");
        }

        /// <summary>The shader, or null while none has been found yet (probes with a cooldown).</summary>
        public static Shader SharedShader
        {
            get
            {
                Probe();
                return _shader;
            }
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void SetOverrideColor(Material material, string property, Color value)
        {
            if (material.HasProperty(property)) material.SetColor(property, value);
        }
    }
}
