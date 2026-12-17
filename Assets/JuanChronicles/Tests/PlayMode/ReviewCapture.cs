using System;
using System.Collections;
using System.IO;
using UnityEngine;

public sealed class ReviewCapture : MonoBehaviour, IDisposable
{
    static ReviewCapture current;
    string folder;
    StreamWriter frames, chapters, taps;
    RenderTexture full, scaled;
    Texture2D pixels;
    float start, next;
    int index;
    static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

    public static bool Active => current;

    public static ReviewCapture Begin(string name)
    {
        if (!File.Exists("Temp/RecordJuanPolish")) return null;
        var capture = new GameObject("Game review capture").AddComponent<ReviewCapture>();
        DontDestroyOnLoad(capture.gameObject);
        current = capture;
        capture.folder = Path.Combine("Temp", "Polish-" + name);
        Directory.CreateDirectory(capture.folder);
        capture.frames = File.CreateText(Path.Combine(capture.folder, "frames.tsv"));
        capture.chapters = File.CreateText(Path.Combine(capture.folder, "chapters.tsv"));
        capture.taps = File.CreateText(Path.Combine(capture.folder, "taps.tsv"));
        capture.start = Time.realtimeSinceStartup;
        capture.scaled = new RenderTexture(960, 540, 0);
        capture.pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
        capture.StartCoroutine(capture.Loop());
        return capture;
    }

    float Seconds => Time.realtimeSinceStartup - start;

    public static void Chapter(string name)
    {
        if (current) current.chapters.WriteLine(FormattableString.Invariant($"{current.Seconds:F3}\t{name}"));
    }

    public static void Mark(Vector2 screen, string name)
    {
        if (current) current.taps.WriteLine(FormattableString.Invariant(
            $"{current.Seconds:F3}\t{screen.x / Screen.width:F4}\t{1 - screen.y / Screen.height:F4}\t{name}"));
    }

    public static void Mark(RectTransform rect, string name)
        => Mark(RectTransformUtility.WorldToScreenPoint(null, rect.position), name);

    IEnumerator Loop()
    {
        while (true)
        {
            yield return EndOfFrame;
            float time = Seconds;
            if (time < next) continue;
            next = time + .091f;
            if (!full || full.width != Screen.width || full.height != Screen.height)
            {
                if (full) { full.Release(); Destroy(full); }
                full = new RenderTexture(Screen.width, Screen.height, 0);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
            var previous = RenderTexture.active;
            Graphics.Blit(full, scaled);
            RenderTexture.active = scaled;
            pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            RenderTexture.active = previous;
            string name = $"frame-{index++:00000}.jpg";
            File.WriteAllBytes(Path.Combine(folder, name), pixels.EncodeToJPG(82));
            frames.WriteLine(FormattableString.Invariant($"{time:F3}\t{name}"));
        }
    }

    public void Dispose()
    {
        if (current != this) return;
        current = null;
        StopAllCoroutines();
        frames.Dispose();
        chapters.Dispose();
        taps.Dispose();
        if (full) { full.Release(); Destroy(full); }
        scaled.Release();
        Destroy(scaled);
        Destroy(pixels);
        Destroy(gameObject);
    }
}
