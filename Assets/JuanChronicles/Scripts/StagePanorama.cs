using UnityEngine;

namespace AntingAnting
{
    // The right half of each source painting mirrors the left half.
    public sealed class StagePanorama : MonoBehaviour
    {
        public SpriteRenderer plate;
        float nativeScale, aspect;
        public Texture2D[] pages;
        [Min(1)] public float sceneryScale = 1;
        [Range(0, 1)] public float verticalFramePosition = 1;
        readonly Sprite[] frames = new Sprite[36];
        Sprite painting;
        SpriteRenderer effects;
        float elapsed;
        int current = -1;
        public int FrameIndex => current;

        public void Prepare()
        {
            var source = plate.sprite;
            var rect = source.rect;
            rect.width *= .5f;
            painting = Sprite.Create(source.texture, rect, Vector2.one * .5f,
                source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            plate.sprite = painting;
            plate.sharedMaterial = Illustrations.Scenery;
            aspect = rect.width / rect.height;
            nativeScale = CameraFraming.ReferenceStageHeight * sceneryScale;
            for (int i = 0; i < frames.Length; i++)
            {
                Texture2D page = pages[i / 12];
                int w = page.width / 2, h = page.height / 6;
                // Bilinear filtering must stay inside the current animation cell.
                var cell = new Rect(i % 2 * w + 1, (5 - i % 12 / 2) * h + 1, w - 2, h - 2);
                frames[i] = Sprite.Create(page, cell, Vector2.one * .5f,
                    (h - 2) / painting.bounds.size.y, 0, SpriteMeshType.FullRect);
            }
            effects = Illustrations.Renderer(plate.transform, "Environmental FX", plate.sortingOrder + 1);
            effects.transform.localScale = new Vector3(painting.bounds.size.x / frames[0].bounds.size.x, 1, 1);
            Tick(0, false);
        }

        public void Tick(float dt, bool reducedMotion)
        {
            elapsed = Mathf.Repeat(elapsed + dt * (reducedMotion ? 6 : 12), frames.Length);
            int next = (int)elapsed;
            if (next == current) return;
            current = next;
            effects.sprite = frames[current];
        }

        public void Tint(Color color) => plate.color = effects.color = color;

        public void Frame(Camera camera, float travel)
        {
            float viewportHeight = camera.orthographicSize * 2;
            float visible = viewportHeight * camera.aspect;
            float artHeight = Mathf.Max(nativeScale, Mathf.Max(viewportHeight, visible / aspect));
            float artWidth = artHeight * aspect;
            float scale = artHeight / painting.bounds.size.y;
            plate.transform.localScale = new Vector3(scale, scale, 1);
            float x = camera.transform.position.x + (.5f - Mathf.Clamp01(travel)) * (artWidth - visible);
            plate.transform.position = new Vector3(x, camera.transform.position.y + (artHeight - viewportHeight) * (verticalFramePosition - .5f), 0);
        }

        void OnDestroy()
        {
            foreach (var frame in frames) if (frame) Destroy(frame);
            if (painting) Destroy(painting);
        }
    }
}
