using UnityEngine;

namespace AntingAnting
{
    // The support and the single painted hull share a rim origin and a physics clock.
    internal sealed class RiverPresentation
    {
        public const float NearBank = -1.65f;
        public const float FarBank = 2.05f;
        const float SteeringSpeed = 4.5f;
        const float DepthSpeed = 2.7f;
        const int WakeCount = 5;
        const int SprayCount = 12;
        readonly Transform hull;
        readonly Rigidbody2D support;
        public float RockAngle => hull.eulerAngles.z;
        readonly SpriteRenderer[] wake = new SpriteRenderer[WakeCount];
        readonly Spray[] spray = new Spray[SprayCount];
        readonly float restX, surface, width;
        Vector2 steeringVelocity;
        float depth;
        public Vector2 DeckPosition => support.position;
        public float VerticalSpeed { get; private set; }
        float time;
        int nextSplash;

        struct Spray
        {
            public SpriteRenderer sprite;
            public float x, size, age, direction;
        }

        public RiverPresentation(Transform parent, SpriteRenderer canoe, BoxCollider2D deck, float surface)
        {
            restX = deck.bounds.center.x;
            width = canoe.bounds.size.x;
            this.surface = surface;
            hull = deck.transform;
            canoe.transform.SetParent(hull, true);
            support = deck.gameObject.AddComponent<Rigidbody2D>();
            support.bodyType = RigidbodyType2D.Kinematic;
            support.interpolation = RigidbodyInterpolation2D.Interpolate;
            var mask = new GameObject("River surface mask",typeof(SpriteMask));
            mask.transform.SetParent(parent,false);
            mask.transform.localPosition = new Vector2(restX,surface-3);
            mask.transform.localScale = new Vector3(48,6,1);
            mask.GetComponent<SpriteMask>().sprite=SceneryMarks.Solid;

            for (int i = 0; i < wake.Length; i++) wake[i] = Mark(parent, "Hull wake", i < 4 ? 4 : 14);
            for (int i = 0; i < spray.Length; i++)
            {
                spray[i].sprite = Mark(parent, "Water contact", 14);
                spray[i].age = 1;
                spray[i].sprite.enabled = false;
            }
        }

        static SpriteRenderer Mark(Transform parent, string name, int order)
        {
            var sprite = Illustrations.Renderer(parent, name, order);
            sprite.sprite = SceneryMarks.Stroke;
            return sprite;
        }

        public void Splash(float x, float size)
        {
            for (int i = -1; i <= 1; i++)
            {
                ref var drop = ref spray[nextSplash++ % spray.Length];
                drop.x = x + i * .19f;
                drop.direction = i;
                drop.size = size * (i == 0 ? 1 : .74f);
                drop.age = 0;
            }
        }

        public float MoveInsideEncounter(Rect bounds)
        {
            var position=support.position;
            float x=Mathf.Clamp(position.x,bounds.xMin,bounds.xMax);
            float shift=x-position.x;
            if(Mathf.Abs(shift)>.001f)
            {
                support.position=new Vector2(x,position.y);
                steeringVelocity.x=0;
            }
            return shift;
        }

        public float Steer(Vector2 input, float dt, bool reducedMotion, Rect navigable)
        {
            time += dt * (reducedMotion ? .46f : 1);
            float sway = reducedMotion ? .48f : 1;
            input = input.sqrMagnitude > .01f ? Vector2.ClampMagnitude(input,1) : Vector2.zero;
            var speed = Vector2.Scale(input,new Vector2(SteeringSpeed,DepthSpeed));
            steeringVelocity = Vector2.MoveTowards(steeringVelocity,speed,dt*14);
            var current = DeckPosition;
            float x = Mathf.Clamp(current.x+steeringVelocity.x*dt,navigable.xMin,navigable.xMax);
            float nextDepth = Mathf.Clamp(depth+steeringVelocity.y*dt,navigable.yMin,navigable.yMax);
            steeringVelocity = new Vector2((x-current.x)/dt,(nextDepth-depth)/dt);
            depth = nextDepth;
            float y = depth+Mathf.Sin(time*2.15f)*.0589f*sway;
            VerticalSpeed = (y-current.y)/dt;
            support.MovePosition(new Vector2(x,y));
            support.MoveRotation(Mathf.Sin(time * 1.65f) * sway);
            for (int i = 0; i < spray.Length; i++) spray[i].age += dt * 1.8f;
            return steeringVelocity.x;
        }

        public Vector2 RiderOffset(Vector2 foot)
        {
            Vector3 local = hull.InverseTransformPoint(foot);
            local.y = 0;
            return (Vector2)hull.TransformPoint(local) - foot;
        }

        public void Frame(bool reducedMotion)
        {
            for (int i = 0; i < wake.Length; i++)
            {
                float wave = Mathf.Repeat(time * .80f + i * .183f, 1);
                bool bow = i == wake.Length-1;
                float direction = steeringVelocity.x < -.30f ? -1 : 1;
                float x = hull.position.x + direction*(bow ? width * (.44f + wave * .12f) : -width * (.40f + wave * (.36f + i * .04f)));
                float y = surface + (i % 3 - 1) * .115f - wave * .11f + hull.localPosition.y;
                Set(wake[i], x, y, width * (.045f + wave * (bow ? .12f : .25f)), .035f + .035f * wave, (i % 3 - 1) * 7,
                    new Color(.79f, .96f, 1, Mathf.Sin(Mathf.PI * wave) * (bow ? .17f : .25f)));
            }
            for (int i = 0; i < spray.Length; i++)
            {
                ref var drop = ref spray[i];
                float age = drop.age;
                drop.sprite.enabled = age < 1;
                if (age >= 1) continue;
                float x = drop.x + age * drop.direction * drop.size;
                float y = surface + Mathf.Sin(age * Mathf.PI) * drop.size * (reducedMotion ? .18f : .48f);
                Set(drop.sprite, x, y, (.20f + age * .88f) * drop.size, .07f + .09f * (1 - age), 38 * drop.direction * (1 - age),
                    new Color(.82f, .96f, 1, (1 - age) * .74f));
            }
        }

        static void Set(SpriteRenderer sprite, float x, float y, float w, float h, float angle, Color color)
        {
            sprite.transform.localPosition = new Vector2(x, y);
            sprite.transform.localScale = new Vector3(w, h * sprite.sprite.bounds.size.x / sprite.sprite.bounds.size.y, 1);
            sprite.transform.localRotation = Quaternion.Euler(0, 0, angle);
            sprite.color = color;
        }
    }

    internal static class SceneryMarks
    {
        static Sprite stroke, glow,solid;
        public static Sprite Solid => solid ? solid : solid = Sprite.Create(Texture2D.whiteTexture,
            new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),Vector2.one*.5f,
            Texture2D.whiteTexture.width,0,SpriteMeshType.FullRect);
        public static Sprite Stroke => stroke ? stroke : stroke = Make(80, 24, false);
        public static Sprite Glow => glow ? glow : glow = Make(64, 64, true);

        static Sprite Make(int width, int height, bool soft)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + .5f) * 2 / width - 1;
                float v = (y + .5f) * 2 / height - 1;
                if (!soft) v += .21f * Mathf.Cos(u * 2.8f) + u * .14f;
                float alpha = Mathf.Clamp01((1 - u*u - v*v) * (soft ? 1 : 2.4f));
                pixels[y * width + x] = new Color32(255,255,255,(byte)(255 * alpha * alpha));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0,0,width,height), Vector2.one*.5f, width, 0, SpriteMeshType.FullRect);
        }
    }
}
