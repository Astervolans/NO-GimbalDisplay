using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GimbalDisplay
{
    /// <summary>
    /// Materials for the HUD overlay mesh.
    ///
    /// The mesh is drawn with <see cref="Graphics.DrawMesh(Mesh, Matrix4x4, Material, int, Camera, int, MaterialPropertyBlock, bool, bool, bool)"/>
    /// inside the render pipeline, so ShaderLab blend states apply normally - unlike UI canvases,
    /// where runtime blend changes were measured to have no effect. Each blend mode therefore gets
    /// its own material (the state is baked when the material is created).
    ///
    /// "Universal Render Pipeline/Particles/Unlit" is used when present: it supports vertex colours
    /// and exposes _SrcBlend/_DstBlend/_Surface/_ZTest.
    /// </summary>
    internal static class OverlayMaterial
    {
        public const int BlendAlpha = 0;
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

        public static Material Create()
        {
            Probe();
            if (_shader == null) return null;

            var material = new Material(_shader)
            {
                name = "GimbalDisplay.Overlay",
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3990,
            };

            Configure(material);
            return material;
        }

        private static void Configure(Material material)
        {
            SetFloat(material, "_Surface", 1f);      // URP: transparent
            // Alpha blending. Screen/Additive were measured to have no effect with the shaders
            // shipped by the game (see README), so they are not exposed.
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_ZTest", (float)CompareFunction.Always);   // never occluded by the cockpit
            SetFloat(material, "_Cull", (float)CullMode.Off);
            SetFloat(material, "_AlphaClip", 0f);
            SetColor(material, "_Color", Color.white);
            SetColor(material, "_BaseColor", Color.white);
            SetColor(material, "_TintColor", Color.white);

            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHABLEND_ON");

            material.SetOverrideTag("RenderType", "Transparent");
        }

        private static void Probe()
        {
            if (_probed) return;
            if (Time.realtimeSinceStartup < _nextProbe) return;
            _nextProbe = Time.realtimeSinceStartup + 5f;

            string[] candidates =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Universal Render Pipeline/Unlit",
                "Particles/Standard Unlit",
                "Sprites/Default",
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
                _description = shader.name;
                _probed = true;
                Plugin.Log.LogInfo("Overlay shader: " + _description
                                   + (_description.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0
                                       ? " (pipeline, alpha)"
                                       : " (fallback)"));
                return;
            }

            if (!_warned)
            {
                _warned = true;
                Plugin.Log.LogWarning("No overlay shader found yet; the HUD overlay keeps retrying.");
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
