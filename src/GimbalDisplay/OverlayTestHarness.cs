using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// Diagnostic (Advanced.OverlayTest): draws a full-screen quad with the overlay material into a
    /// RenderTexture for Alpha, Screen and Additive mode and logs the resulting brightness. This
    /// bypasses the game camera and the menu UI, so it directly answers whether the blend modes
    /// actually differ.
    /// </summary>
    internal sealed class OverlayTestHarness : MonoBehaviour
    {
        public static bool Running { get; private set; }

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
            for (int i = 0; i < 60 && OverlayMaterial.ShaderName == "<none>"; i++)
            {
                yield return null;
            }

            if (OverlayMaterial.ShaderName == "<none>")
            {
                Plugin.Log.LogWarning("Overlay test aborted: no usable shader.");
                Finish();
                yield break;
            }

            const int size = 32;
            var target = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32);
            target.Create();

            var background = new Color(0.2f, 0.2f, 0.2f, 1f);
            Material material = OverlayMaterial.Create();
            if (material != null)
            {
                Graphics.SetRenderTarget(target);
                GL.Clear(true, true, background);
                Graphics.Blit(Texture2D.whiteTexture, target, material);
                Graphics.SetRenderTarget(null);

                float mean = ReadMean(target, size);
                Save(target, size, Path.Combine(_directory, "overlay-test.png"));
                Plugin.Log.LogInfo("Overlay test: alpha"
                                   + " mean brightness " + mean.ToString("0.000")
                                   + " (SrcBlend=" + ReadFloat(material, "_SrcBlend")
                                   + ", DstBlend=" + ReadFloat(material, "_DstBlend") + ")");

                UnityEngine.Object.Destroy(material);
            }

            yield return null;

            target.Release();
            UnityEngine.Object.Destroy(target);
            Finish();
        }

        private void Finish()
        {
            Running = false;
            Destroy(gameObject);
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
