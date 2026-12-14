using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// Diagnostic (Advanced.OverlayTest): draws a quad with the overlay material through
    /// <see cref="Graphics.DrawMesh(Mesh, Matrix4x4, Material, int, Camera, int, MaterialPropertyBlock, bool, bool, bool)"/>
    /// into a RenderTexture, once per blend mode, and logs the brightness. Also draws a control quad
    /// with the URP particle shader to prove the drawing path itself works on this build.
    /// </summary>
    internal sealed class OverlayTestHarness : MonoBehaviour
    {
        public static bool Running { get; private set; }

        private const int TestLayer = 31;

        private string _directory;

        public static void Begin(string directory)
        {
            if (Running) return;
            Running = true;

            var go = new GameObject("GimbalDisplay.OverlayTest");
            go.hideFlags = HideFlags.HideAndDontSave;
            var harness = go.AddComponent<OverlayTestHarness>();
            harness._directory = directory;
            harness.StartCoroutine(harness.Run());
        }

        private IEnumerator Run()
        {
            for (int i = 0; i < 120 && OverlayMaterial.ShaderName == "<none>"; i++)
            {
                yield return null;
            }

            const int size = 64;
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
            target.Create();

            var cameraObject = new GameObject("GimbalDisplay.TestCam");
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            var testCamera = cameraObject.AddComponent<Camera>();
            testCamera.clearFlags = CameraClearFlags.SolidColor;
            testCamera.backgroundColor = new Color(0.2f, 0.2f, 0.2f, 1f);
            testCamera.cullingMask = 1 << TestLayer;
            testCamera.targetTexture = target;
            testCamera.orthographic = true;
            testCamera.orthographicSize = 0.75f;
            testCamera.nearClipPlane = 0.1f;
            testCamera.farClipPlane = 10f;
            testCamera.transform.position = new Vector3(0f, 0f, -2f);
            testCamera.transform.rotation = Quaternion.identity;

            var tint = new Color(0.36f, 1f, 0.48f, 0.5f);
            Mesh quad = BuildQuad(tint);

            string[] names = { "alpha", "screen", "additive", "control-urp" };
            var materials = new Material[4];
            for (int i = 0; i < 3; i++)
            {
                materials[i] = OverlayMaterial.Create(i);
            }

            materials[3] = CreateControlMaterial();

            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                // The real overlay carries its colour in vertex colours; keep _Color white so a
                // visible tint proves the shader multiplies them.
                if (materials[i].HasProperty("_Color")) materials[i].SetColor("_Color", Color.white);

                Graphics.SetRenderTarget(target);
                GL.Clear(true, true, new Color(0.2f, 0.2f, 0.2f, 1f));
                Graphics.SetRenderTarget(null);

                Graphics.DrawMesh(quad, Matrix4x4.identity, materials[i], TestLayer, testCamera, 0, null,
                    false, false, false);
                testCamera.Render();

                float mean = ReadMean(target, size);
                Save(target, size, Path.Combine(_directory, "overlay-test-" + names[i] + ".png"));
                Plugin.Log.LogInfo("Overlay test: " + names[i]
                                   + " mean " + mean.ToString("0.000")
                                   + " (shader=" + materials[i].shader.name
                                   + ", ZTest=" + ReadFloat(materials[i], "_ZTest")
                                   + ", SrcBlend=" + ReadFloat(materials[i], "_SrcBlend")
                                   + ", DstBlend=" + ReadFloat(materials[i], "_DstBlend") + ")");

                UnityEngine.Object.Destroy(materials[i]);
                yield return null;
            }

            UnityEngine.Object.Destroy(quad);
            testCamera.targetTexture = null;
            UnityEngine.Object.Destroy(cameraObject);
            target.Release();
            UnityEngine.Object.Destroy(target);
            Finish();
        }

        private static Material CreateControlMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void Finish()
        {
            Running = false;
            Destroy(gameObject);
        }

        private static Mesh BuildQuad(Color tint)
        {
            var mesh = new Mesh { name = "GimbalDisplay.TestQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            });
            var color = (Color32)tint;
            mesh.SetColors(new[] { color, color, color, color });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float ReadFloat(Material material, string property)
        {
            return material != null && material.HasProperty(property) ? material.GetFloat(property) : float.NaN;
        }

        private static Texture2D ReadTexture(RenderTexture target, int size)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            texture.Apply(false);
            RenderTexture.active = previous;
            return texture;
        }

        private static float ReadMean(RenderTexture target, int size)
        {
            Texture2D texture = ReadTexture(target, size);
            Color32[] pixels = texture.GetPixels32();
            double total = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                total += (pixels[i].r + pixels[i].g + pixels[i].b) / (3.0 * 255.0);
            }

            UnityEngine.Object.Destroy(texture);
            return (float)(total / pixels.Length);
        }

        private static void Save(RenderTexture target, int size, string path)
        {
            try
            {
                Texture2D texture = ReadTexture(target, size);
                byte[] png = ImageConversion.EncodeToPNG(texture);
                UnityEngine.Object.Destroy(texture);

                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllBytes(path, png);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogWarning("Overlay test save failed: " + exception);
            }
        }
    }
}
