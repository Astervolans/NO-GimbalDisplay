using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GimbalDisplay
{
    /// <summary>
    /// Material for the HUD overlay mesh.
    ///
    /// The mesh is drawn with <see cref="Graphics.DrawMesh(Mesh, Matrix4x4, Material, int, Camera, int, MaterialPropertyBlock, bool, bool, bool)"/>
    /// inside the render pipeline, using the built-in "Hidden/Internal-Colored" shader (the one
    /// Debug.DrawLine uses). It exposes the state properties the overlay needs and was verified
    /// in game through the DrawMesh path:
    ///
    /// - <c>_ZTest = Always</c> + <c>_ZWrite = Off</c>: cockpit structure / the airframe can never
    ///   occlude the lines (the URP particle shader used before had no _ZTest, which caused the
    ///   residual occlusion);
    /// - <c>_SrcBlend/_DstBlend</c>: blend modes really change (Alpha / Screen / Additive measured
    ///   at different brightness), unlike the URP particle shader;
    /// - vertex colours are multiplied, so the line colours and soft-edge gradients live in the mesh.
    /// </summary>
    internal static class OverlayMaterial
    {
        public const int BlendAlpha = 0;
        public const int BlendScreen = 1;
        public const int BlendAdditive = 2;

        private static Shader _shader;
        private static string _description = "<none>";
        private static bool _probed;
        private static float _nextProbe;
        private static bool _warned;

        public static string ShaderName
        {
            get
            {
                Probe();
                return _description;
            }
        }

        public static Material Create(int blend)
        {
            Probe();
            if (_shader == null) return null;

            var material = new Material(_shader)
            {
                name = "GimbalDisplay.Overlay." + blend,
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3990,
            };

            Configure(material, blend);
            return material;
        }

        private static void Configure(Material material, int blend)
        {
            switch (blend)
            {
                case BlendScreen:
                    // 1 - (1-src)(1-dst): exact screen blend for a straight (non-premultiplied) source.
                    SetFloat(material, "_SrcBlend", (float)BlendMode.OneMinusDstColor);
                    SetFloat(material, "_DstBlend", (float)BlendMode.One);
                    break;
                case BlendAdditive:
                    SetFloat(material, "_SrcBlend", (float)BlendMode.One);
                    SetFloat(material, "_DstBlend", (float)BlendMode.One);
                    break;
                default:
                    SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
                    SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    break;
            }

            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_ZTest", (float)CompareFunction.Always);   // never occluded by the cockpit
            SetFloat(material, "_Cull", (float)CullMode.Off);
            SetColor(material, "_Color", Color.white);
            material.SetOverrideTag("RenderType", "Transparent");
        }

        private static void Probe()
        {
            if (_probed) return;
            if (Time.realtimeSinceStartup < _nextProbe) return;
            _nextProbe = Time.realtimeSinceStartup + 5f;

            Shader shader = Find("Hidden/Internal-Colored");
            if (shader != null)
            {
                _shader = shader;
                _probed = true;
                _description = "Hidden/Internal-Colored (ZTest Always, blend switchable)";
                Plugin.Log.LogInfo("Overlay shader: " + _description);
                return;
            }

            if (!_warned)
            {
                _warned = true;
                Plugin.Log.LogWarning("Hidden/Internal-Colored is unavailable; the HUD overlay will "
                                      + "retry, and may not render above the cockpit.");
            }
        }

        private static Shader Find(string name)
        {
            try
            {
                return Shader.Find(name);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void SetColor(Material material, string property, Color value)
        {
            if (material.HasProperty(property)) material.SetColor(property, value);
        }
    }
}
