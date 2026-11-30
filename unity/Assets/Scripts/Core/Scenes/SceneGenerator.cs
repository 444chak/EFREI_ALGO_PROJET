using System;

namespace Spatial
{
    /// <summary>Une scène : les objets et les limites du monde.</summary>
    public sealed class Scene
    {
        public Entity[] Entities;
        public int Count;

        /// <summary>Le monde : les objets rebondissent sur ses bords.</summary>
        public Aabb Bounds;
    }

    /// <summary>Fabrique des scènes de test à partir d'une <see cref="SceneConfig"/>.</summary>
    public static class SceneGenerator
    {
        public static Scene Generate(SceneConfig config)
        {
            var rng = new Rng(config.Seed);
            float w = config.WorldSize;

            var scene = new Scene
            {
                Entities = new Entity[config.Count],
                Count = config.Count,
                Bounds = new Aabb(new Vec2(0f, 0f), new Vec2(w, w)),
            };

            // Centres des amas (tirés même en mode Uniform, pour que la suite
            // des nombres aléatoires ne dépende pas du mode choisi).
            var clusterCenters = new Vec2[Math.Max(1, config.ClusterCount)];
            for (int i = 0; i < clusterCenters.Length; i++)
                clusterCenters[i] = new Vec2(rng.Range(0.1f * w, 0.9f * w), rng.Range(0.1f * w, 0.9f * w));
            float clusterSpread = 0.03f * w; // écart-type d'un amas

            for (int i = 0; i < config.Count; i++)
            {
                float radius = PickRadius(config, rng);

                Vec2 pos;
                if (config.Distribution == Distribution.Uniform)
                {
                    pos = new Vec2(rng.Range(0f, w), rng.Range(0f, w));
                }
                else
                {
                    Vec2 c = clusterCenters[i % clusterCenters.Length];
                    pos = new Vec2(rng.NextGaussian(c.X, clusterSpread), rng.NextGaussian(c.Y, clusterSpread));
                }
                // On garde le centre dans le monde
                pos = new Vec2(Geometry.Clamp(pos.X, 0f, w), Geometry.Clamp(pos.Y, 0f, w));

                float angle = rng.Range(0f, 2f * MathF.PI);
                float speed = rng.Range(0f, config.MaxSpeed);

                scene.Entities[i] = new Entity
                {
                    Id = i,
                    Pos = pos,
                    Radius = radius,
                    Vel = new Vec2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed),
                };
            }
            return scene;
        }

        static float PickRadius(SceneConfig config, Rng rng)
        {
            // On tire toujours les 2 nombres, même en mode homogène :
            // ainsi, à graine égale, les positions sont les mêmes quel que soit le mode de taille.
            float isBig = rng.NextFloat();
            float t = rng.NextFloat();

            if (config.Sizes == SizeMode.Homogeneous)
                return config.BaseRadius;

            return isBig < 0.95f
                ? config.BaseRadius * (0.5f + t * 1.0f)    // petit : 0.5 à 1.5
                : config.BaseRadius * (5f + t * 15f);      // très gros : 5 à 20
        }
    }
}
