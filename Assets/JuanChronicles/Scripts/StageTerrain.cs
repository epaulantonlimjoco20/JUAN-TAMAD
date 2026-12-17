using UnityEngine;

namespace AntingAnting
{
    internal static class StageTerrain
    {
        // The imported crop's pivot is the walking surface. Mirror successive
        // tiles so both sides of each seam use the same painted edge.
        public static void DressRoute(BoxCollider2D ground, Sprite tile)
        {
            Bounds route = ground.bounds;
            float width = tile.bounds.size.x;
            int count = Mathf.CeilToInt(route.size.x / width);
            for (int i = 0; i < count; i++)
            {
                var edge = Illustrations.Renderer(ground.transform, "Natural ground", 3);
                edge.sprite = tile;
                if (Illustrations.Scenery) edge.sharedMaterial = Illustrations.Scenery;
                edge.flipX = (i & 1) != 0;
                edge.transform.position = new Vector3(route.min.x + (i + .5f) * width, route.max.y, 0);
            }
        }
    }
}
