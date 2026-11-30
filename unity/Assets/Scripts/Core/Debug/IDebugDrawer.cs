namespace Spatial
{
    /// <summary>Couleur RGBA (0 à 1), sans dépendre de Unity.</summary>
    public struct DebugColor
    {
        public float R, G, B, A;

        public DebugColor(float r, float g, float b, float a = 1f)
        {
            R = r; G = g; B = b; A = a;
        }
    }

    /// <summary>
    /// "Crayon" que les algorithmes utilisent pour dessiner leur structure
    /// (cases de la grille, nœuds d'un arbre...).
    /// Le Core ne connaît pas Unity : c'est la partie Unity qui implémente cette interface.
    /// </summary>
    public interface IDebugDrawer
    {
        void DrawLine(Vec2 a, Vec2 b, DebugColor color);
        void DrawRect(Aabb box, DebugColor color);
        void FillRect(Aabb box, DebugColor color);
    }
}
