using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace AntingAnting
{
    // The world and painted layers use the whole display. Only foreground UI
    // reserves these margins, including space for a temporary system swipe.
    public sealed class MobileDisplay : IDisposable
    {
        Vector4 margins; // normalized left, bottom, right, top
        public float Density { get; private set; }

        public Rect SafeArea(int width, int height)
        {
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, width, height);
            var result = Rect.MinMaxRect(Mathf.Max(safe.xMin, margins.x * width),
                Mathf.Max(safe.yMin, margins.y * height),
                Mathf.Min(safe.xMax, (1 - margins.z) * width),
                Mathf.Min(safe.yMax, (1 - margins.w) * height));
            return result.width > 0 && result.height > 0 ? result : safe;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        const AndroidWindowInsets.Type Bars = AndroidWindowInsets.Type.NavigationBars |
                                              AndroidWindowInsets.Type.StatusBars;
        readonly int sdk;
        volatile bool active, disposed;
        bool barsVisible, readPending, readAgain;
        float restoreAt = float.PositiveInfinity;
        int width, height;

        public MobileDisplay()
        {
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            sdk = version.GetStatic<int>("SDK_INT");
            Density = AndroidApplication.currentConfiguration.densityDpi / 160f;
            AndroidApplication.onWindowInsetsChanged += InsetsChanged;
            AndroidApplication.onConfigurationChanged += ConfigurationChanged;
            SetActive(true);
        }

        void ConfigurationChanged(AndroidConfiguration configuration) => RefreshMargins();

        void InsetsChanged(AndroidWindowInsets insets)
        {
            RefreshMargins();
            if (!active || sdk < 30) return;
            bool shown = insets.IsVisible(AndroidWindowInsets.Type.StatusBars) ||
                         insets.IsVisible(AndroidWindowInsets.Type.NavigationBars);
            // Let Android handle a transient swipe. Recover once if the bars stay
            // up without a focus change. Repeated layout callbacks cannot loop.
            if (shown && !barsVisible && float.IsPositiveInfinity(restoreAt))
                restoreAt = Time.realtimeSinceStartup + 4;
            barsVisible = shown;
        }

        public void SetActive(bool value)
        {
            active = value;
            restoreAt = float.PositiveInfinity;
            if (!active) return;
            if (!Screen.fullScreen && !AndroidApplication.isInMultiWindowMode)
                Screen.fullScreen = true;
            Restore();
            // A returning Activity can reapply its window flags after focus.
            restoreAt = Time.realtimeSinceStartup + .45f;
        }

        public void Tick()
        {
            if (!active) return;
            if (Screen.width != width || Screen.height != height)
            {
                width = Screen.width;
                height = Screen.height;
                RefreshMargins();
            }
            if (Time.realtimeSinceStartup < restoreAt) return;
            restoreAt = float.PositiveInfinity;
            Restore();
        }

        void Restore()
        {
            RefreshMargins();
            if (AndroidApplication.isInMultiWindowMode) return;
            if (sdk >= 30)
            {
                // Unity 6 uses WindowInsetsController for API 30 and newer.
                var insets = AndroidApplication.currentWindowInsets;
                insets.SetSystemBarsBehavior(AndroidWindowInsets.SystemBarsBehavior.ShowTransientBarsBySwipe);
                insets.Hide(Bars);
                return;
            }
            AndroidApplication.InvokeOnUIThread(() =>
            {
                if (disposed || !active) return;
                using var window = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getWindow");
                using var decor = window.Call<AndroidJavaObject>("getDecorView");
                // IMMERSIVE_STICKY, FULLSCREEN, HIDE_NAVIGATION and the three LAYOUT flags.
                const int immersive = 4096 | 4 | 2 | 256 | 512 | 1024;
                decor.Call("setSystemUiVisibility", decor.Call<int>("getSystemUiVisibility") | immersive);
            });
        }

        void RefreshMargins()
        {
            if (disposed) return;
            if (readPending) { readAgain = true; return; }
            readPending = true;
            AndroidApplication.InvokeOnUIThread(() =>
            {
                Vector4 next = default;
                float density = 0;
                string error = null;
                try
                {
                    var activity = AndroidApplication.currentActivity;
                    using var resources = activity.Call<AndroidJavaObject>("getResources");
                    using var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics");
                    density = metrics.Get<float>("density");
                    using var window = activity.Call<AndroidJavaObject>("getWindow");
                    using var decor = window.Call<AndroidJavaObject>("getDecorView");
                    using var root = decor.Call<AndroidJavaObject>("getRootWindowInsets");
                    float w = decor.Call<int>("getWidth"), h = decor.Call<int>("getHeight");
                    if (root != null && w > 0 && h > 0)
                    {
                        var edges = ReadEdges(root);
                        next = new Vector4(edges.x / w, edges.y / h, edges.z / w, edges.w / h);
                    }
                }
                catch (AndroidJavaException e) { error = e.Message; }
                AndroidApplication.InvokeOnUnityMainThread(() =>
                {
                    readPending = false;
                    if (disposed) return;
                    if (error != null) Debug.LogWarning("Using Unity safe area. " + error);
                    margins = next;
                    if (density > 0) Density = density;
                    if (readAgain)
                    {
                        readAgain = false;
                        RefreshMargins();
                    }
                });
            });
        }

        Vector4 ReadEdges(AndroidJavaObject root)
        {
            if (sdk >= 30)
            {
                using var type = new AndroidJavaClass("android.view.WindowInsets$Type");
                int mask = type.CallStatic<int>("systemBars") | type.CallStatic<int>("displayCutout") |
                           type.CallStatic<int>("systemGestures");
                using var edges = root.Call<AndroidJavaObject>("getInsetsIgnoringVisibility", mask);
                var result = Edges(edges);
                if (sdk >= 31)
                {
                    // A rectangular safe area can otherwise reach into a curved corner.
                    for (int i = 0; i < 4; i++)
                    {
                        using var corner = root.Call<AndroidJavaObject>("getRoundedCorner", i);
                        if (corner == null) continue;
                        float pad = corner.Call<int>("getRadius") * .30f;
                        int x = i == 0 || i == 3 ? 0 : 2, y = i < 2 ? 3 : 1;
                        result[x] = Mathf.Max(result[x], pad);
                        result[y] = Mathf.Max(result[y], pad);
                    }
                }
                return result;
            }
            var stable = new Vector4(root.Call<int>("getStableInsetLeft"), root.Call<int>("getStableInsetBottom"),
                root.Call<int>("getStableInsetRight"), root.Call<int>("getStableInsetTop"));
            if (sdk >= 29)
            {
                using var gestures = root.Call<AndroidJavaObject>("getSystemGestureInsets");
                stable = Vector4.Max(stable, Edges(gestures));
            }
            return stable;
        }

        static Vector4 Edges(AndroidJavaObject edges) => new Vector4(edges.Get<int>("left"),
            edges.Get<int>("bottom"), edges.Get<int>("right"), edges.Get<int>("top"));

        public void Dispose()
        {
            disposed = true;
            AndroidApplication.onWindowInsetsChanged -= InsetsChanged;
            AndroidApplication.onConfigurationChanged -= ConfigurationChanged;
        }
#else
        public void SetActive(bool value) { }
        public void Tick() { }
        public void Dispose() { }
#endif
    }
}
