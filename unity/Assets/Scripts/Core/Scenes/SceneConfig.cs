using System;

namespace Spatial
{
    /// <summary>Comment les objets sont répartis dans le monde.</summary>
    public enum Distribution
    {
        /// <summary>Partout avec la même probabilité.</summary>
        Uniform,
        /// <summary>Regroupés en amas (loi normale autour de quelques centres).</summary>
        Clustered,
    }

    /// <summary>Taille des objets.</summary>
    public enum SizeMode
    {
        /// <summary>Tous le même rayon.</summary>
        Homogeneous,
        /// <summary>95 % de petits objets, 5 % de très gros (jusqu'à 20× plus grands).</summary>
        Variable,
    }

    /// <summary>Tous les paramètres d'une scène de test.</summary>
    public sealed class SceneConfig
    {
        public int Count = 1000;
        public Distribution Distribution = Distribution.Uniform;
        public SizeMode Sizes = SizeMode.Homogeneous;
        public ulong Seed = 42;

        /// <summary>
        /// Espacement moyen entre deux objets. Le monde grandit avec Count pour garder
        /// une densité constante : sinon le nombre de collisions exploserait avec N
        /// pour tous les algorithmes, et on ne mesurerait plus que ça.
        /// </summary>
        public float Spacing = 10f;

        /// <summary>Rayon de référence des objets.</summary>
        public float BaseRadius = 1f;

        /// <summary>Nombre d'amas (mode Clustered).</summary>
        public int ClusterCount = 10;

        /// <summary>Vitesse maximale des objets (unités / seconde).</summary>
        public float MaxSpeed = 10f;

        /// <summary>Côté du monde carré [0, WorldSize] x [0, WorldSize].</summary>
        public float WorldSize => MathF.Sqrt(Math.Max(Count, 1)) * Spacing;

        public SceneConfig Clone() => (SceneConfig)MemberwiseClone();

        public override string ToString() => Count + " objets, " + Distribution + ", " + Sizes;
    }
}
