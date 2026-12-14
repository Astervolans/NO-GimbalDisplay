using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// A ScreenSpaceOverlay graphic that renders the prebuilt line ribbon. Keeping the mesh in a
    /// Graphic (instead of Graphics.DrawMesh) puts the HUD above every camera - so neither the
    /// cockpit camera nor the airframe can ever cover it - while the canvas sorting order keeps it
    /// below the game's own HUD canvases.
    /// </summary>
    internal sealed class OverlayGraphic : MaskableGraphic
    {
        internal readonly List<Vector3> Vertices = new List<Vector3>(8192);
        internal readonly List<Color32> Colors = new List<Color32>(8192);
        internal readonly List<int> Triangles = new List<int>(16384);

        internal void Clear()
        {
            Vertices.Clear();
            Colors.Clear();
            Triangles.Clear();
        }

        internal void Commit()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();

            int count = Mathf.Min(Vertices.Count, Colors.Count);
            for (int i = 0; i < count; i++)
            {
                vertexHelper.AddVert(Vertices[i], Colors[i], Vector2.zero);
            }

            for (int i = 0; i + 2 < Triangles.Count; i += 3)
            {
                int a = Triangles[i];
                int b = Triangles[i + 1];
                int c = Triangles[i + 2];
                if (a < count && b < count && c < count)
                {
                    vertexHelper.AddTriangle(a, b, c);
                }
            }
        }
    }
}
