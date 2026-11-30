namespace Spatial
{
    /// <summary>
    /// Un objet du monde. Les objets sont des cercles.
    /// (Nommé "Entity" et pas "Object" pour éviter la confusion avec UnityEngine.Object.)
    /// </summary>
    public struct Entity
    {
        /// <summary>Identifiant = indice de l'objet dans le tableau (obligatoire, tous les algos s'en servent).</summary>
        public int Id;

        /// <summary>Position du centre.</summary>
        public Vec2 Pos;

        public float Radius;

        /// <summary>Vitesse, en unités par seconde.</summary>
        public Vec2 Vel;

        /// <summary>Boîte englobante du cercle.</summary>
        public Aabb Bounds => Aabb.FromCircle(Pos, Radius);
    }
}
