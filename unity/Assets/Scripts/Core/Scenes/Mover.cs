namespace Spatial
{
    /// <summary>Fait avancer les objets et les fait rebondir sur les bords du monde.</summary>
    public static class Mover
    {
        public static void Step(Scene scene, float dt)
        {
            Aabb world = scene.Bounds;
            Entity[] entities = scene.Entities;

            for (int i = 0; i < scene.Count; i++)
            {
                // "ref" : on modifie directement l'élément du tableau, pas une copie
                // (Entity est une struct, donc sans ref on travaillerait sur une copie).
                ref Entity e = ref entities[i];
                e.Pos = e.Pos + e.Vel * dt;

                if (e.Pos.X < world.Min.X) { e.Pos.X = world.Min.X; e.Vel.X = -e.Vel.X; }
                if (e.Pos.X > world.Max.X) { e.Pos.X = world.Max.X; e.Vel.X = -e.Vel.X; }
                if (e.Pos.Y < world.Min.Y) { e.Pos.Y = world.Min.Y; e.Vel.Y = -e.Vel.Y; }
                if (e.Pos.Y > world.Max.Y) { e.Pos.Y = world.Max.Y; e.Vel.Y = -e.Vel.Y; }
            }
        }
    }
}
