using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AntingAnting
{
    public sealed class ChronicleUI
    {
        public static readonly Color Ink = new Color32(20, 30, 50, 255);
        public static readonly Color Paper = new Color32(255, 229, 182, 255);
        public static readonly Color Gold = new Color32(255, 189, 67, 255);
        static readonly Color Plum = new Color32(46, 26, 49, 255);
        static readonly Vector2 Center = Vector2.one * .5f;
        static readonly Vector2 Top = new Vector2(.5f, 1);
        static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        readonly List<PadView> livePads = new List<PadView>(7);

        public readonly RectTransform ScreenRoot, Safe;
        public RectTransform Full { get; private set; }
        readonly MobileDisplay display;
        RawImage backdrop;
        bool porch;
        float density;
        public RectTransform Body { get; private set; }
        readonly Font bodyFont, emphasisFont, headingFont;
        readonly ChronicleInput input;
        readonly Preferences settings;
        internal bool InComicScene { private get; set; }

        Rect safeLast;
        Vector2 layoutArea;
        Action layoutPads;
        int width, height;
        Text health, key, boss, objective, toast, interaction;
        RectTransform bossPanel, objectivePanel, toastPanel, interactPad, page;
        Image healthFill, bossFill, toastIcon;
        RectTransform saveOverlay;
        GameObject selectionBeforeSave;
        Text saveMessage;
        float toastLeft, toastDuration;
        CanvasGroup toastFade, sceneFade;
        float sceneFadeLeft;
        sealed class ActionMeter
        {
            public Image face,shade,sweep;
            public Text number;
            public int lastTenth=-1;
        }
        ActionMeter jumpMeter,dodgeMeter,specialMeter;

        public ChronicleUI(Transform host, ChronicleInput input, Preferences settings, MobileDisplay display)
        {
            this.display = display;
            this.input = input;
            this.settings = settings;
            var view = new GameObject("Komiks UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            view.transform.SetParent(host, false);
            var canvas = view.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = view.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            ScreenRoot = (RectTransform)canvas.transform;
            Safe = Rect(ScreenRoot, "Safe area", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var events = new GameObject("UI input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(host, false);
            // The module installs its default multi-touch actions in OnEnable.
            events.GetComponent<InputSystemUIInputModule>().pointerBehavior =
                UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack;
            bodyFont = Resources.Load<Font>("Chronicles/Typography/Carlito-Regular");
            emphasisFont = Resources.Load<Font>("Chronicles/Typography/Carlito-Bold");
            headingFont = Resources.Load<Font>("Chronicles/Typography/DynaPuff-SemiBold");
            Fit();
            Reset();
        }

        public void Fit()
        {
            int w = Math.Max(1, Screen.width), h = Math.Max(1, Screen.height);
            var safe = display.SafeArea(w, h);
            bool resized = safe != safeLast || width != w || height != h || density != display.Density;
            if (resized)
            {
                width = w;
                height = h;
                density = display.Density;
                safeLast = safe;
                Safe.anchorMin = new Vector2(safe.xMin / w, safe.yMin / h);
                Safe.anchorMax = new Vector2(safe.xMax / w, safe.yMax / h);
                FitArtwork();
            }
            if (!resized && layoutArea == Safe.rect.size) return;
            layoutArea = Safe.rect.size;
            FitToSafe(page);
            FitToSafe(saveOverlay);
            layoutPads?.Invoke();
        }

        void FitToSafe(RectTransform frame)
        {
            if (!frame) return;
            frame.localScale = Vector3.one * Mathf.Clamp(
                Mathf.Min(Safe.rect.width / frame.sizeDelta.x, Safe.rect.height / frame.sizeDelta.y), .01f, 1);
        }

        public void Reset()
        {
            if (EventSystem.current && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject(null);
            if (Body)
            {
                Body.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(Body.gameObject);
            }
            if (Full)
            {
                Full.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(Full.gameObject);
            }
            backdrop = null;
            Full = Rect(ScreenRoot, "Full screen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Full.SetAsFirstSibling();
            Body = Rect(Safe, "View", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            health = key = boss = objective = toast = interaction = null;
            bossPanel = objectivePanel = toastPanel = interactPad = page = null;
            healthFill = bossFill = toastIcon = null;
            toastLeft = 0;
            toastFade = null;
            jumpMeter = dodgeMeter = specialMeter = null;
            livePads.Clear();
            layoutPads = null;
        }

        public RectTransform Page()
        {
            if (!page)
            {
                page = At(Body, "Landscape layout", Center, 0, 0, 1280, 720);
                FitToSafe(page);
            }
            return page;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = min;
            r.anchorMax = max;
            r.sizeDelta = size;
            r.anchoredPosition = pos;
            return r;
        }

        public static RectTransform At(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h)
            => Rect(parent, name, anchor, anchor, new Vector2(x, y), new Vector2(w, h));

        public static Image Background(RectTransform r, Color color, bool raycast = false)
        {
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        static Sprite Artwork(string name)
        {
            if (art.TryGetValue(name, out var sprite)) return sprite;
            var texture = Resources.Load<Texture2D>("Chronicles/Design/" + name);
            if (!texture) throw new InvalidOperationException("Missing UI artwork " + name);
            Vector4 border = name switch
            {
                "indigo_modal_blank" => new Vector4(37, 31, 37, 31),
                "plum_nameplate_blank" => new Vector4(43, 19, 43, 19),
                "health_frame_empty" or "slider_track" => new Vector4(33, 12, 33, 12),
                _ when name.Contains("_button_") => new Vector4(45, 23, 45, 23),
                _ => Vector4.zero
            };
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Center, 100, 0, SpriteMeshType.FullRect, border);
            art.Add(name, sprite);
            return sprite;
        }

        public static Image Skin(RectTransform r, string asset, bool raycast = false)
        {
            var image = Background(r, Color.white, raycast);
            ApplySkin(image, asset);
            return image;
        }

        static void ApplySkin(Image image, string asset)
        {
            image.sprite = Artwork(asset);
            image.type = image.sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            image.preserveAspect = image.type == Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1.75f;
        }

        public Text Label(RectTransform r, string value, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool strong = false, bool display = false)
        {
            var text = r.gameObject.AddComponent<Text>();
            text.font = display ? headingFont : strong ? emphasisFont : bodyFont;
            text.color = color;
            text.fontSize = size;
            text.alignment = align;
            text.text = value;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        public Text Line(Transform parent, string value, int size, float x, float y, float w, float h, Color color)
            => Label(At(parent, "Label", Center, x, y, w, h), value, size, color);

        public Text Heading(Transform parent, string value, int size, float x, float y, float w, float h, bool outlined = false)
        {
            var label = Label(At(parent, "Heading", Center, x, y, w, h), value, size, Gold, display: true);
            if (outlined) OutlineText(label);
            return label;
        }

        public Button Button(Transform parent, string text, float x, float y, float w, float h, Action callback, bool primary = false, int captionSize = 0)
        {
            var r = At(parent, text, Center, x, y, w, h);
            string style = primary ? "orange_button_" : "plum_button_";
            var image = Skin(r, style + "normal", true);
            var button = AttachButton(image, callback);
            button.transition = Selectable.Transition.SpriteSwap;
            var pressed = Artwork(style + "pressed");
            button.spriteState = new SpriteState { highlightedSprite = pressed, selectedSprite = pressed, pressedSprite = pressed, disabledSprite = Artwork(style + "disabled") };
            bool largeAction = h >= 60 || primary && h >= 52;
            int size = captionSize > 0 ? captionSize : Mathf.RoundToInt(h * (largeAction ? .51f : .44f));
            var caption = Label(At(r, "Caption", Center, 0, 0, w - 46, h - 12), text, size, Paper,
                strong: true, display: largeAction || !InComicScene);
            FitCaption(caption);
            SelectFirst(button);
            return button;
        }

        static void FitCaption(Text caption)
        {
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            while (caption.fontSize > 14 && caption.preferredWidth > caption.rectTransform.rect.width)
                caption.fontSize--;
        }

        internal Action OnTap;
        Button AttachButton(Image image, Action callback)
        {
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => { OnTap?.Invoke(); callback(); });
            return button;
        }

        public Button SelectableTile(Image frame, Action callback)
        {
            frame.raycastTarget = true;
            var button = AttachButton(frame, callback);
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1, .84f, .54f);
            button.colors = colors;
            return button;
        }

        static void SelectFirst(Button button)
        {
            if (EventSystem.current && !EventSystem.current.currentSelectedGameObject) button.Select();
        }

        public Button IconButton(Transform parent, string name, string icon, Vector2 anchor, float x, float y, float size,
            Action callback, string backing = null)
        {
            var hit = At(parent, name, anchor, x, y, size, size);
            var button = AttachButton(Background(hit, Color.clear, true), callback);
            if (backing != null) Skin(At(hit, "Backing", Center, 0, 0, size, size), backing);
            float iconSize = backing == null ? size - 6 : size * .79f;
            button.targetGraphic = Skin(At(hit, "Icon", Center, 0, 0, iconSize, iconSize), icon);
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1, .84f, .56f);
            colors.pressedColor = new Color(.86f, .67f, .43f);
            button.colors = colors;
            return button;
        }

        public Slider Slider(Transform parent, string name, float x, float y, float width, float min, float max, float value, Action<float> changed)
        {
            var r = At(parent, name, Center, x, y, width, 45);
            Background(r, Color.clear, true);
            var track = At(r, "Track", Center, 0, 0, width - 26, 20);
            Skin(track, "slider_track");
            var range = Rect(track, "Range", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10));
            var fill = Rect(range, "Value", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Background(fill, new Color32(232, 142, 43, 255));
            var thumb = At(range, "Thumb", Center, 0, 0, 28, 28);
            var knob = Skin(thumb, "slider_thumb");
            var slider = r.gameObject.AddComponent<Slider>();
            slider.targetGraphic = knob;
            slider.fillRect = fill;
            slider.handleRect = thumb;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => changed(v));
            return slider;
        }

        public RectTransform Card(string title, float w, float h, Transform parent = null, float shadeOpacity = .72f)
        {
            var shade = Rect(parent ? parent : Page(), "Overlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var tint = new Color(.08f, .045f, .10f, shadeOpacity);
            if (!parent)
                Background(Rect(Full, "Dimmer", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), tint);
            Background(shade, parent ? tint : Color.clear, true);
            var card = At(shade, title, Center, 0, 0, w, h);
            Skin(card, "indigo_modal_blank", true);
            var header = At(card, "Heading plate", Top, 0, -41, Mathf.Min(w - 36, Mathf.Max(289, title.Length * 20 + 78)), 72);
            Skin(header, "orange_button_normal");
            var caption = Label(Rect(header, "Title", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-44, -10)),
                title, 40, Paper, display: true);
            FitCaption(caption);
            return card;
        }

        public RawImage Picture(RectTransform r, string path)
            => Picture(r,Illustrations.Texture(path));

        public RawImage Picture(RectTransform r,Texture2D texture)
        {
            var image = r.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        public RawImage Backdrop(string path)
        {
            var r = Rect(Full, "Illustrated background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            backdrop = Picture(r, path);
            porch = path == "Design/porch";
            FitArtwork();
            return backdrop;
        }

        void FitArtwork()
        {
            if (!backdrop) return;
            float aspect = (float)width / height;
            float source = (float)backdrop.texture.width / backdrop.texture.height;
            backdrop.uvRect = ArtworkCrop(aspect, source, porch);
        }

        public static Rect ArtworkCrop(float aspect, float source, bool porch)
        {
            // On wide phones extend only the landscape at the left of the porch
            // using mirrored texture sampling. Keep Juan's head and feet in frame.
            float w = Mathf.Min(porch ? 1.4f : 1, aspect / source);
            float h = w * source / aspect;
            float x = porch ? (w > 1 ? 1 - w : (1 - w) * .78f) : (1 - w) * .5f;
            return new Rect(x, (1 - h) * .5f, w, h);
        }

        sealed class PadView
        {
            public RectTransform rect, hit;
            public CanvasGroup opacity;
            public Image highlight;
            public float opacitySetting;
        }

        static RectTransform PadGroup(Transform parent, string name)
            => Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        PadView Pad(RectTransform parent, string action, string asset, string caption = null, bool live = true)
        {
            float size = ControlPlacement.Size(action);
            var pad = At(parent, action, Center, 0, 0, size, size);
            var hit = At(pad, "Touch target", Center, 0, 0, size, size);
            Background(hit, Color.clear, true);
            var selection = Skin(At(pad, "Selected control", Center, 0, 0, size + 12, size + 12), "joystick_ring");
            selection.color = Gold;
            selection.enabled = false;
            selection.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            RectTransform thumb = null;
            bool stick = action == "Move" || action == "Attack";
            if (stick)
            {
                var well = Skin(At(pad, "Stick backing", Center, 0, 0, size - 8, size - 8), "plum_circle_blank");
                well.color = new Color(1, 1, 1, .49f);
                thumb = At(pad, "Thumb", Center, 0, 0, size * (action=="Attack"?49f:40f)/106f, size * (action=="Attack"?49f:40f)/106f);
                Skin(thumb, action=="Attack"?"attack":"joystick_thumb");
            }
            var face = Skin(At(pad, "Face", Center, 0, 0, size, size), stick?"joystick_ring":asset);
            if (thumb) thumb.SetAsLastSibling();
            if (caption != null)
            {
                var label = Label(At(pad, "Caption", new Vector2(.5f, 0), 0, -19, 124, 34), caption, 25, Paper, strong: true);
                OutlineText(label);
                if (live && action == "Interact") interaction = label;
            }
            var view = new PadView { rect = pad, hit = hit, opacity = pad.gameObject.AddComponent<CanvasGroup>(), highlight = selection };
            if (live)
            {
                var finger = pad.gameObject.AddComponent<FingerControl>();
                livePads.Add(view);
                finger.hit = hit;
                finger.action = action;
                finger.input = input;
                finger.face = face;
                finger.knob = thumb;
                if (action == "Interact") interactPad = pad;
            }
            return view;
        }

        public bool IsUnderTouchPad(Vector2 screenPoint)
        {
            foreach (var pad in livePads)
                if (pad.rect.gameObject.activeInHierarchy && FingerControl.Contains(pad.rect,screenPoint,null)) return true;
            return false;
        }

        // Near a camera limit Juan can walk directly behind a stick. Leave
        // its capture and position intact and reduce only the visual opacity.
        public void KeepPlayerVisible(Vector2 screenPoint)
        {
            foreach (var pad in livePads)
            {
                if (!pad.rect.gameObject.activeInHierarchy) continue;
                float radius = pad.rect.rect.width * pad.rect.lossyScale.x * .65f;
                bool overPlayer = ((Vector2)pad.rect.position - screenPoint).sqrMagnitude < radius * radius;
                float opacity = overPlayer ? Mathf.Min(.32f, pad.opacitySetting) : pad.opacitySetting;
                if (pad.opacity.alpha != opacity) pad.opacity.alpha = opacity;
            }
        }

        float MinimumTouchSize => 48 * density * 720 / Mathf.Max(1, safeLast.height);

        static void LayoutPad(PadView pad, ControlPlacement placement, RectTransform area,
            ControlLayout.Target target, bool selected = false)
        {
            string action = pad.rect.name;
            float scale = placement.VisualScale(action);
            pad.rect.anchorMin = pad.rect.anchorMax = target.anchor;
            pad.rect.anchoredPosition = Vector2.zero;
            pad.rect.localScale = Vector3.one * (scale * area.rect.height / 720f);
            pad.hit.sizeDelta = Vector2.one * (target.diameter / scale);
            pad.opacity.alpha = pad.opacitySetting = placement.Read(action).Opacity;
            pad.highlight.enabled = selected;
            if (selected) pad.rect.SetAsLastSibling();
        }

        internal static string PadIcon(string action,string equipped) => action switch
        {
            "Move" => "joystick_ring", "Attack" => "attack", "Jump" => "jump", "Dodge" => "dodge",
            "Special" => equipped, "Interact" => "interact", _ => "pause"
        };

        public RectTransform LessonPad(RectTransform trail, string action, string icon, ControlPlacement placement)
        {
            var pad = Pad(trail, action, icon, live: false);
            var layout = new ControlLayout();
            layout.Arrange(placement, ControlPlacement.StageActions, trail.rect.width / trail.rect.height, MinimumTouchSize);
            LayoutPad(pad, placement, trail, layout[Array.IndexOf(ControlPlacement.StageActions, action)]);
            // A lesson shows one control at a time, at full contrast against the illustration.
            pad.opacity.alpha = 1;
            pad.opacity.blocksRaycasts = false;
            return pad.rect;
        }

        public void FitControlPreview(RectTransform preview,Action refresh)
        {
            layoutPads=()=>
            {
                float aspect=Mathf.Max(1,Safe.rect.width/Mathf.Max(1,Safe.rect.height));
                float width=Mathf.Min(704f,396f*aspect);
                preview.sizeDelta=new Vector2(width,width/aspect);
                refresh();
            };
            layoutPads();
        }

        public Action<string> ControlPreview(RectTransform parent, ControlPlacement placement,
            Action<string> selected, Action moved, Action<bool> overlapChanged, string equipped, bool map)
        {
            var pads = new List<PadView>();
            var layout = new ControlLayout();
            var actions = map ? ControlPlacement.MapActions : ControlPlacement.StageActions;
            bool dragging = false;
            void Show(string selectedAction)
            {
                layout.Arrange(placement, actions, parent.rect.width / parent.rect.height, MinimumTouchSize, !dragging);
                for (int i = 0; i < pads.Count; i++)
                    LayoutPad(pads[i], placement, parent, layout[i], selectedAction == actions[i]);
                overlapChanged(dragging && layout.Overlap);
            }
            foreach (string action in actions)
            {
                var view = Pad(parent, action, PadIcon(action,equipped), live: false);
                pads.Add(view);
                var drag = view.rect.gameObject.AddComponent<ControlPositionDrag>();
                drag.Hit = view.hit;
                drag.Area = parent;
                drag.ActionName = action;
                drag.Select = selected;
                drag.Move = (name, point) =>
                {
                    dragging = true;
                    placement.Move(name, point);
                    Show(name);
                    placement.Move(name, view.rect.anchorMin);
                    moved();
                };
            }
            return Show;
        }

        public void Controls(bool stage, string ability = "shield", Action collection = null)
        {
            Reset();
            var left = PadGroup(Body, "Movement");
            var right = PadGroup(Body, "Actions");
            var pause = PadGroup(Body, "Pause corner");
            var placement = settings.placement;
            var actions = stage ? ControlPlacement.StageActions : ControlPlacement.MapActions;
            var layout = new ControlLayout();
            var pads = new List<PadView> { Pad(left, "Move", "joystick_ring") };
            if (stage)
            {
                foreach (string action in actions)
                {
                    if (action == "Move" || action == "Pause") continue;
                    var pad=Pad(right,action,PadIcon(action,ability));
                    pads.Add(pad);
                    if(action=="Jump")jumpMeter=MeterOnButton(pad);
                    if(action=="Dodge")dodgeMeter=MeterOnButton(pad);
                    if(action=="Special")specialMeter=MeterOnButton(pad);
                }
            }
            else
            {
                pads.Add(Pad(right, "Interact", "interact", "Enter"));
                interactPad.gameObject.SetActive(false);
            }
            pads.Add(Pad(pause, "Pause", "pause"));
            layoutPads = () =>
            {
                layout.Arrange(placement, actions, Body.rect.width / Mathf.Max(1, Body.rect.height), MinimumTouchSize);
                for (int i = 0; i < pads.Count; i++) LayoutPad(pads[i], placement, Body, layout[i]);
                if (interaction)
                {
                    var caption = interaction.rectTransform;
                    float scale = Mathf.Max(.001f, interactPad.localScale.x);
                    float radius = interactPad.rect.height * scale * .5f;
                    var area = Body.rect.size;
                    Vector2 center = interactPad.anchorMin * area;
                    bool above = center.y - radius < 38;
                    caption.anchorMin = caption.anchorMax = new Vector2(.5f, above ? 1 : 0);
                    caption.localScale = Vector3.one / scale;
                    float x = Mathf.Clamp(center.x, 62, area.x - 62) - center.x;
                    caption.anchoredPosition = new Vector2(x, above ? 19 : -19) / scale;
                }
                if (objective && objectivePanel.gameObject.activeSelf) FitGuide();
            };
            layoutPads();

            if (stage)
            {
                health=PlayerHealth(Body,out healthFill);
                bossPanel = At(Body, "Boss status", Top, 0, -61, 324, 92);
                var titlePlate = At(bossPanel, "Boss plate", Center, 0, 15, 324, 60);
                Skin(titlePlate, "plum_nameplate_blank");
                boss = Label(Rect(titlePlate, "Boss", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-50, -10)),
                    "", 34, Paper, display: true);
                boss.resizeTextForBestFit = true;
                boss.resizeTextMinSize = 22;
                boss.resizeTextMaxSize = 34;
                boss.horizontalOverflow = HorizontalWrapMode.Wrap;
                bossFill = Meter(At(bossPanel, "Boss health", Center, 0, -29, 285, 20));
                bossPanel.gameObject.SetActive(false);
            }
            else
            {
                var keyPlate = At(Body, "Collection counter", Vector2.up, 78, -35, 124, 42);
                Skin(keyPlate, "plum_nameplate_blank");
                Skin(At(keyPlate, "Key icon", Center, -27, 0, 29, 23), "key");
                key = Label(At(keyPlate, "Count", Center, 17, 0, 56, 34), "", 25, Paper, strong: true);
                if (collection != null)
                    AttachButton(Background(At(keyPlate, "Keys", Center, 0, 0, keyPlate.sizeDelta.x, 53), Color.clear, true), collection);
                health = Label(At(Body, "Time of day", Vector2.up, 204, -35, 116, 38), "", 26, Paper, TextAnchor.MiddleLeft, strong: true);
                OutlineText(health);
            }

            objectivePanel = At(Body, "Objective panel", Top, 0, -10, 450, 56);
            objectivePanel.pivot = Top;
            Skin(objectivePanel, "plum_nameplate_blank");
            objective = Label(Rect(objectivePanel, "Objective", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-56, -18)), "", 27, Paper, strong: true);
            objectivePanel.gameObject.SetActive(false);

            toastPanel=At(Body,"Notice panel",Vector2.up,169,stage?-102:-65,310,56);
            toastPanel.pivot=Top;
            Skin(toastPanel,"plum_nameplate_blank");
            toastFade=toastPanel.gameObject.AddComponent<CanvasGroup>();
            toastIcon=Skin(At(toastPanel,"Key",Center,-119,0,25,20),"key");
            toast=Label(At(toastPanel,"Notice",Center,0,0,252,42),"",22,Paper,strong:true);
            toastPanel.gameObject.SetActive(false);
        }

        public Text PlayerHealth(RectTransform parent,out Image fill)
        {
            var plate=At(parent,"Player health",Vector2.up,174,-32,187,35);
            fill=Meter(plate);
            var label=Label(Rect(plate,"Health",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero),"",22,Paper,strong:true);
            OutlineText(label);
            Skin(At(parent,"Juan portrait",Vector2.up,43,-46,65,65),"juan_portrait");
            return label;
        }

        static Image Meter(RectTransform r)
        {
            Skin(r, "health_frame_empty");
            var fill = Skin(Rect(r, "Fill", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-15, -8)), "health_fill_red");
            fill.preserveAspect = false;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            return fill;
        }

        internal static void OutlineText(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Plum;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        static void Set(Text text, string value)
        {
            if (text && text.text != value) text.text = value;
        }

        public void SaveProblem(string reason, Action retry)
        {
            if (!saveOverlay)
            {
                selectionBeforeSave = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                Body.gameObject.SetActive(false);
                saveOverlay = At(Safe, "Save recovery", Center, 0, 0, 1280, 720);
                FitToSafe(saveOverlay);
                var card = Card("Save interrupted", 620, 350, saveOverlay);
                saveMessage = Line(card, "", 21, 0, 12, 548, 132, Paper);
                Button(card, "Retry save", 0, -103, 240, 52, retry, true).Select();
            }
            saveMessage.text = reason;
        }

        public void CloseSaveProblem()
        {
            saveOverlay.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(saveOverlay.gameObject);
            saveOverlay = null;
            saveMessage = null;
            Body.gameObject.SetActive(true);
            if (EventSystem.current && selectionBeforeSave && selectionBeforeSave.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(selectionBeforeSave);
            selectionBeforeSave = null;
        }

        ActionMeter MeterOnButton(PadView pad)
        {
            var face=pad.rect.Find("Face").GetComponent<Image>();
            Image Disc(string name,float alpha)
            {
                var disc=Skin(Rect(pad.rect,name,Vector2.zero,Vector2.one,Vector2.zero,new Vector2(-6,-6)),"plum_circle_blank");
                disc.color=new Color(.10f,.055f,.13f,alpha);
                return disc;
            }
            var shade=Disc("Unavailable",.26f);
            var sweep=Disc("Cooldown sweep",.50f);
            sweep.type=Image.Type.Filled;sweep.fillMethod=Image.FillMethod.Radial360;
            sweep.fillOrigin=(int)Image.Origin360.Top;
            var number=Label(Rect(pad.rect,"Countdown",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero),
                "",30,Paper,strong:true);
            OutlineText(number);
            return new ActionMeter{face=face,shade=shade,sweep=sweep,number=number};
        }

        public void Cooldowns(JuanActor actor)
        {
            if(jumpMeter==null)return;
            UpdateMeter(jumpMeter,actor.CanJump,actor.TimeToFloor(),actor.JumpFlightDuration);
            UpdateMeter(dodgeMeter,actor.ActionsEnabled && actor.DodgeRemaining<=0,actor.DodgeRemaining,actor.DodgeCooldownLength);
            UpdateMeter(specialMeter,actor.CanCast,actor.Recharge,actor.SpecialCooldownLength);
        }

        static void UpdateMeter(ActionMeter meter,bool ready,float remaining,float duration)
        {
            meter.shade.enabled=!ready;
            meter.sweep.enabled=remaining>0;
            meter.sweep.fillAmount=duration>0?Mathf.Clamp01(remaining/duration):0;
            int tenth=Mathf.CeilToInt(remaining*10);
            if(meter.lastTenth==tenth)return;
            meter.lastTenth=tenth;
            meter.number.text=tenth==0?"":tenth<10?(tenth/10f).ToString("0.0") : Mathf.CeilToInt(remaining).ToString();
        }

        public void StageStatus(int hp, int max, string ability, EnemyActor enemy, string guide)
        {
            float fraction = Mathf.Clamp01((float)hp / max);
            healthFill.fillAmount = fraction;
            healthFill.color = fraction <= .25f ? new Color(1, .68f, .57f) : Color.white;
            Set(health, $"{hp} / {max}");
            if(specialMeter.face.sprite!=Artwork(ability))ApplySkin(specialMeter.face,ability);
            bossPanel.gameObject.SetActive(enemy);
            if (enemy)
            {
                Set(boss, enemy.HudName);
                bossFill.fillAmount = enemy.HealthFraction;
            }
            Guide(enemy ? "" : guide);
        }

        public void MapStatus(string time, int keys, string prompt, string guide)
        {
            Set(health, time);
            Set(key, $"{keys}/4");
            interactPad.gameObject.SetActive(prompt.Length > 0);
            Set(interaction, prompt);
            Guide(guide);
        }

        void Guide(string value)
        {
            if (objective.text == value) return;
            Set(objective, value);
            objectivePanel.gameObject.SetActive(value.Length > 0);
            if (value.Length > 0) FitGuide();
        }

        void FitGuide()
        {
            // Leave the player gauges or the map clock clear on the left of the centered plaque.
            const float sideSpace = 330;
            float available = Mathf.Max(200, Body.rect.width - 2 * sideSpace);
            float width = Mathf.Clamp(Mathf.Ceil(objective.preferredWidth) + 60, 200, available);
            objectivePanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            objectivePanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(56, Mathf.Ceil(objective.preferredHeight) + 22));
        }

        public void Tell(string value, float seconds = 2.2f, bool keyFound = false)
        {
            if (!toastPanel) return;
            toastPanel.gameObject.SetActive(true);
            toastIcon.enabled = keyFound;
            toast.rectTransform.anchoredPosition = keyFound ? new Vector2(12, 0) : Vector2.zero;
            Set(toast, value);
            float textHeight = Mathf.Max(34, Mathf.Ceil(toast.preferredHeight));
            toast.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);
            toastPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight + 20);
            toastLeft=toastDuration=seconds;
            toastFade.alpha=1;
        }

        public void RevealScene()
        {
            if (settings.reducedMotion) return;
            if (!sceneFade)
            {
                var veil = Rect(ScreenRoot, "Scene fade", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Background(veil, Ink);
                sceneFade = veil.gameObject.AddComponent<CanvasGroup>();
                sceneFade.interactable = sceneFade.blocksRaycasts = false;
            }
            sceneFade.alpha = .88f;
            sceneFadeLeft = .24f;
            sceneFade.gameObject.SetActive(true);
        }

        CanvasGroup entrance;
        float entranceAge;
        public void BossEntrance(int index)
        {
            if(entrance)UnityEngine.Object.Destroy(entrance.gameObject);
            var card=At(Safe,"Boss introduction",new Vector2(.32f,.72f),0,0,386,98);
            entrance=card.gameObject.AddComponent<CanvasGroup>();
            entrance.blocksRaycasts=false;
            entrance.interactable=false;
            entranceAge=0;
            Skin(card,"plum_nameplate_blank");
            Line(card,index==4?"FINAL FORM":"STAGE 0"+(index+1)+"  •  BOSS",18,0,25,310,25,Paper);
            Heading(card,index==4?"Eclipse":Campaign.BossNames[index],35,0,-9,340,52,true);
        }
        public void ClearEntrance()
        {
            if(entrance)UnityEngine.Object.Destroy(entrance.gameObject);
            entrance=null;
        }
        public void Tick(float dt)
        {
            if(entrance)
            {
                entranceAge+=dt;
                entrance.transform.SetAsLastSibling();
                float opacity=Mathf.Clamp01(Mathf.Min(entranceAge/.18f,(2.55f-entranceAge)/.34f));
                entrance.alpha=opacity;
                if(!settings.reducedMotion)entrance.transform.localScale=Vector3.one*(.92f+.08f*opacity);
                if(entranceAge>=2.55f)ClearEntrance();
            }
            Fit();
            if (sceneFadeLeft > 0)
            {
                sceneFadeLeft = Mathf.Max(0, sceneFadeLeft - dt);
                sceneFade.alpha = sceneFadeLeft * (.88f / .24f);
                if (sceneFadeLeft == 0) sceneFade.gameObject.SetActive(false);
            }
            if(toastLeft>0 && toastPanel)
            {
                toastLeft-=dt;
                toastFade.alpha=Mathf.Clamp01(toastLeft/.38f);
                if(toastIcon.enabled && !settings.reducedMotion)
                    toastIcon.rectTransform.localScale=Vector3.one*(1+Mathf.Clamp01((.34f-(toastDuration-toastLeft))/.34f)*.32f);
                if(toastLeft<=0)toastPanel.gameObject.SetActive(false);
            }
        }

        public static void ReleaseArtwork()
        {
            foreach (var sprite in art.Values) UnityEngine.Object.Destroy(sprite);
            art.Clear();
        }
    }
}
