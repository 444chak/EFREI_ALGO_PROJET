using System.Collections.Generic;
using Spatial;
using UnityEngine;

/// <summary>
/// Dessin "immédiat" avec l'API GL de Unity : lignes, rectangles, cercles.
/// On accumule tout dans des listes pendant l'image, puis Flush() envoie tout d'un coup.
///
/// Implémente IDebugDrawer : les algorithmes du Core peuvent donc dessiner leur structure
/// (cases, nœuds...) sans rien connaître de Unity.
/// </summary>
public sealed class GLDraw : IDebugDrawer
{
    readonly Material material;
    readonly Vector2[] unitCircle;

    readonly List<Vector3> quadVerts = new List<Vector3>();
    readonly List<Color> quadColors = new List<Color>();
    readonly List<Vector3> triVerts = new List<Vector3>();
    readonly List<Color> triColors = new List<Color>();
    readonly List<Vector3> lineVerts = new List<Vector3>();
    readonly List<Color> lineColors = new List<Color>();

    public GLDraw(int circleSegments = 16)
    {
        // Shader fourni par Unity, celui de l'exemple officiel de la documentation de GL
        material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        material.SetInt("_ZWrite", 0);

        unitCircle = new Vector2[circleSegments + 1];
        for (int i = 0; i <= circleSegments; i++)
        {
            float a = 2f * Mathf.PI * i / circleSegments;
            unitCircle[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
    }

    public void Dispose()
    {
        Object.Destroy(material);
    }

    // ---------------- IDebugDrawer (appelé par les algorithmes du Core) ----------------

    public void DrawLine(Vec2 a, Vec2 b, DebugColor c) => Line(ToVector(a), ToVector(b), ToColor(c));
    public void DrawRect(Aabb box, DebugColor c) => RectOutline(box, ToColor(c));

    public void FillRect(Aabb box, DebugColor c)
    {
        Color color = ToColor(c);
        AddQuadVertex(box.Min.X, box.Min.Y, color);
        AddQuadVertex(box.Max.X, box.Min.Y, color);
        AddQuadVertex(box.Max.X, box.Max.Y, color);
        AddQuadVertex(box.Min.X, box.Max.Y, color);
    }

    // ---------------- Utilisé par la visualisation ----------------

    public void Line(Vector2 a, Vector2 b, Color c)
    {
        lineVerts.Add(a); lineColors.Add(c);
        lineVerts.Add(b); lineColors.Add(c);
    }

    public void RectOutline(Aabb box, Color c)
    {
        var bl = new Vector2(box.Min.X, box.Min.Y);
        var br = new Vector2(box.Max.X, box.Min.Y);
        var tr = new Vector2(box.Max.X, box.Max.Y);
        var tl = new Vector2(box.Min.X, box.Max.Y);
        Line(bl, br, c); Line(br, tr, c); Line(tr, tl, c); Line(tl, bl, c);
    }

    public void FillCircle(Vector2 center, float radius, Color c)
    {
        for (int i = 0; i < unitCircle.Length - 1; i++)
        {
            triVerts.Add(center); triColors.Add(c);
            triVerts.Add(center + unitCircle[i] * radius); triColors.Add(c);
            triVerts.Add(center + unitCircle[i + 1] * radius); triColors.Add(c);
        }
    }

    /// <summary>Petit losange (2 triangles) : un marqueur bien moins coûteux qu'un cercle.</summary>
    public void FillDiamond(Vector2 center, float size, Color c)
    {
        Vector2 l = center + new Vector2(-size, 0f), r = center + new Vector2(size, 0f);
        Vector2 b = center + new Vector2(0f, -size), t = center + new Vector2(0f, size);
        triVerts.Add(l); triColors.Add(c); triVerts.Add(b); triColors.Add(c); triVerts.Add(r); triColors.Add(c);
        triVerts.Add(l); triColors.Add(c); triVerts.Add(r); triColors.Add(c); triVerts.Add(t); triColors.Add(c);
    }

    public void CircleOutline(Vector2 center, float radius, Color c)
    {
        for (int i = 0; i < unitCircle.Length - 1; i++)
            Line(center + unitCircle[i] * radius, center + unitCircle[i + 1] * radius, c);
    }

    /// <summary>Envoie tout ce qui a été accumulé à la carte graphique, puis vide les listes.</summary>
    public void Flush()
    {
        material.SetPass(0);
        GL.PushMatrix();
        GL.MultMatrix(Matrix4x4.identity);
        Emit(GL.QUADS, quadVerts, quadColors);     // fond : cases de la structure
        Emit(GL.TRIANGLES, triVerts, triColors);   // objets
        Emit(GL.LINES, lineVerts, lineColors);     // traits par-dessus
        GL.PopMatrix();

        quadVerts.Clear(); quadColors.Clear();
        triVerts.Clear(); triColors.Clear();
        lineVerts.Clear(); lineColors.Clear();
    }

    static void Emit(int mode, List<Vector3> verts, List<Color> colors)
    {
        if (verts.Count == 0) return;
        GL.Begin(mode);
        for (int i = 0; i < verts.Count; i++)
        {
            GL.Color(colors[i]);
            GL.Vertex(verts[i]);
        }
        GL.End();
    }

    void AddQuadVertex(float x, float y, Color c)
    {
        quadVerts.Add(new Vector3(x, y, 0f));
        quadColors.Add(c);
    }

    static Vector2 ToVector(Vec2 v) => new Vector2(v.X, v.Y);
    static Color ToColor(DebugColor c) => new Color(c.R, c.G, c.B, c.A);
}
