using UnityEngine;

namespace AntingAnting
{
    // Work in units of 1/720 of the usable height in both the editor and live HUD.
    // Never write transient cutout or aspect corrections back into a campaign.
    public sealed class ControlLayout
    {
        public struct Target
        {
            public Vector2 anchor;
            public float diameter;
        }

        const float Height = 720, Margin = 5, Gap = 6;
        readonly Target[] targets = new Target[ControlPlacement.Actions.Length];
        public Target this[int index] => targets[index];
        public bool Overlap { get; private set; }

        public void Arrange(ControlPlacement placement, string[] actions, float aspect,
            float minimum, bool resolve = true)
        {
            float width = Height * Mathf.Max(1, aspect);
            Overlap = false;
            var bounds = new Vector2(width, Height);
            for (int i = 0; i < actions.Length; i++)
            {
                string name = actions[i];
                float size = ControlPlacement.Size(name) * placement.VisualScale(name);
                float diameter = Mathf.Max(size + 16, minimum);
                float radius = diameter * .5f;
                // Even a press at the outer rim must have room to start an outward flick.
                float inset = radius + (name == "Attack" ? Mathf.Max(Margin, size * .08f) : Margin);
                Vector2 anchor = placement.Position(name);
                // Keep the preset clusters within thumb reach on ultrawide screens.
                if (placement.Read(name).edgeRelative)
                {
                    float fromEdge = Mathf.Min(anchor.x, 1 - anchor.x) * 1280 / width;
                    anchor.x = anchor.x < .5f ? fromEdge : 1 - fromEdge;
                }
                Vector2 desired = Vector2.Scale(anchor, bounds);
                desired.x = Mathf.Clamp(desired.x, inset, width - inset);
                desired.y = Mathf.Clamp(desired.y, inset, Height - inset);

                bool Free(Vector2 p)
                {
                    // Reserve the health, collection, objective and boss row.
                    if (p.y + radius > Height - 125 && p.x - radius < width - 235) return false;
                    for (int j = 0; j < i; j++)
                    {
                        float reach = radius + targets[j].diameter * .5f + Gap;
                        if ((Vector2.Scale(targets[j].anchor, bounds) - p).sqrMagnitude < reach * reach)
                            return false;
                    }
                    return true;
                }

                if (!Free(desired))
                {
                    Overlap = true;
                    if (resolve)
                    {
                        // Only runs on layout changes. Prefer the closest free point.
                        float best = float.PositiveInfinity;
                        Vector2 result = desired;
                        for (float y = inset; y <= Height - inset; y += 9)
                        for (float x = inset; x <= width - inset; x += 9)
                        {
                            var p = new Vector2(x, y);
                            float distance = (p - desired).sqrMagnitude;
                            if (distance < best && Free(p)) { best = distance; result = p; }
                        }
                        desired = result;
                    }
                }
                targets[i] = new Target
                {
                    anchor = desired == Vector2.Scale(anchor, bounds) ? anchor : new Vector2(desired.x / width, desired.y / Height),
                    diameter = diameter
                };
            }
        }
    }
}
