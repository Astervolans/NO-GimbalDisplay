using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// Diagnostic (Advanced.OverlayTest): draws a circular test pattern on the same overlay canvas /
    /// material the mod uses, saves one screenshot to BepInEx/plugins/GimbalDisplay/overlay-test.png
    /// and stops. Useful for judging the soft edges without entering a mission.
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
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32100;

            var canvasRect = gameObject.GetComponent<RectTransform>();
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;

            var linesObject = new GameObject("Lines");
            linesObject.transform.SetParent(transform, false);
            var linesRect = linesObject.AddComponent<RectTransform>();
            linesRect.anchorMin = Vector2.zero;
            linesRect.anchorMax = Vector2.one;
            linesRect.offsetMin = Vector2.zero;
            linesRect.offsetMax = Vector2.zero;
            linesRect.pivot = Vector2.zero;

            var graphic = linesObject.AddComponent<ScreenLinesGraphic>();
            graphic.raycastTarget = false;
            graphic.color = Color.white;
            graphic.SoftEdges = true;

            Material material = OverlayMaterial.Create();
            if (material == null)
            {
                Plugin.Log.LogWarning("Overlay test aborted: no usable shader.");
                Finish();
                yield break;
            }

            graphic.material = material;

            // Wait for the loading screen to go away so the screenshot shows a stable background.
            while (Time.realtimeSinceStartup < 15f)
            {
                yield return new WaitForSecondsRealtime(0.5f);
            }

            BuildPattern(graphic);
            graphic.SetVerticesDirty();
            yield return new WaitForSecondsRealtime(1f);

            string path = Path.Combine(_directory, "overlay-test.png");
            Capture(path);
            Finish();
        }

        private void Finish()
        {
            Running = false;
            Destroy(gameObject);
        }

        /// <summary>
        /// CaptureScreenshot only writes on some setups; capture the backbuffer directly and encode
        /// it ourselves so the diagnostic always produces a file.
        /// </summary>
        private static void Capture(string path)
        {
            try
            {
                Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
                if (texture == null)
                {
                    Plugin.Log.LogWarning("Overlay test: capture returned no texture.");
                    return;
                }

                byte[] png = ImageConversion.EncodeToPNG(texture);
                UnityEngine.Object.Destroy(texture);

                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllBytes(path, png);
                Plugin.Log.LogInfo("Overlay test screenshot: " + path + " (" + png.Length + " bytes)");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogWarning("Overlay test capture failed: " + exception);
            }
        }

        private static void BuildPattern(ScreenLinesGraphic graphic)
        {
            graphic.Clear();

            float width = Screen.width;
            float height = Screen.height;
            var center = new Vector2(width * 0.5f, height * 0.5f);
            float radius = Mathf.Min(width, height) * 0.22f;
            var color = new Color32(92, 255, 122, 235);

            int steps = 180;
            Vector2 previous = center + new Vector2(radius, 0f);
            for (int i = 1; i <= steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                graphic.AddSegment(previous, point, color, 3f);
                previous = point;
            }

            float inner = radius - 12f;
            previous = center + new Vector2(inner, 0f);
            for (int i = 1; i <= steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * inner;
                graphic.AddSegment(previous, point, color, 1.2f);
                previous = point;
            }

            graphic.AddSegment(new Vector2(center.x - radius * 1.6f, center.y),
                new Vector2(center.x + radius * 1.6f, center.y), color, 2.4f);
        }
    }
}
