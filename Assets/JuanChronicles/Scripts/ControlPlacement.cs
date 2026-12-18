using System;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AntingAnting
{
    [Serializable]
    public sealed class ControlPlacement
    {
        [Serializable]
        public struct Offset
        {
            public float x, y, scale, opacity;
            public bool edgeRelative;

            [JsonIgnore] public Vector2 Position => new Vector2(x, y);
            [JsonIgnore] public float Scale => float.IsFinite(scale) && scale > 0 ? Mathf.Clamp(scale, Preferences.MinControlSize, Preferences.MaxControlSize) : 1;
            [JsonIgnore] public float Opacity => float.IsFinite(opacity) && opacity > 0 ? Mathf.Clamp(opacity, Preferences.MinControlOpacity, Preferences.MaxControlOpacity) : Preferences.DefaultControlOpacity;
        }

        public static readonly string[] Actions = { "Move", "Attack", "Jump", "Dodge", "Special", "Interact", "Pause" };
        public static readonly string[] StageActions = { "Move", "Attack", "Jump", "Dodge", "Special", "Pause" };
        public static readonly string[] MapActions = { "Move", "Interact", "Pause" };
        public static string Label(string action) => action=="Attack" ? "Aim / Shoot" : action;
        static readonly Vector2 Design = new Vector2(1280, 720);
        public Offset move, attack, dodge, jump, special, interact, pause;
        public bool normalized;
        public int layoutVersion;
        public bool legacySizing;
        public string preset = "Default";

        public ControlPlacement Copy() => (ControlPlacement)MemberwiseClone();

        public void Ensure(float legacySize, float legacyOpacity)
        {
            if (normalized)
            {
                if (layoutVersion < 3)
                {
                    if (preset is "Default" or "Compact" or "Left-handed" or "Right-handed")
                        UsePreset(preset);
                    else
                    {
                        legacySizing = true;
                        layoutVersion = 3;
                    }
                }
                return;
            }
            bool customized = legacySize!=1 || (legacyOpacity!=.72f && legacyOpacity!=Preferences.DefaultControlOpacity);
            foreach(string action in Actions)
            {
                var old=Read(action);
                if(old.x!=0 || old.y!=0)customized=true;
            }
            if(!customized){UsePreset("Default");return;}
            foreach (string action in Actions)
            {
                var value = Read(action);
                float x = float.IsFinite(value.x) ? value.x : 0;
                float y = float.IsFinite(value.y) ? value.y : 0;
                var point = LegacyCenter(action) + new Vector2(x / Design.x, y / Design.y) * legacySize;
                value.x = Mathf.Clamp01(point.x);
                value.y = Mathf.Clamp01(point.y);
                value.scale = action == "Pause" ? 1 : legacySize;
                value.opacity = action == "Pause" ? Preferences.DefaultControlOpacity : legacyOpacity;
                Write(action, value);
            }
            preset = "Custom";
            normalized = true;
            layoutVersion = 3;
            legacySizing = true;
        }

        public void Reset() => UsePreset("Default");

        public void UsePreset(string name)
        {
            if (name == "Custom")
            {
                preset = name;
                return;
            }
            preset = name;
            normalized = true;
            layoutVersion = 3;
            legacySizing = false;
            foreach (string action in Actions)
            {
                var center = Default(action);
                bool gameplay=action!="Pause" && action!="Interact";
                if (name=="Left-handed" && action!="Pause") center.x=1-center.x;
                float scale=gameplay && name=="Compact" ? .8f : 1f;
                if (name=="Right-handed" && action=="Attack")
                {
                    center.x-=.014f;
                    scale=1.15f;
                }
                Write(action, new Offset
                {
                    x = center.x, y = center.y, scale = scale, edgeRelative = true,
                    opacity = Preferences.DefaultControlOpacity
                });
            }
        }

        public static Vector2 Default(string action) => action switch
        {
            "Move" => new Vector2(.096f, .17f),
            "Attack" => new Vector2(.904f, .17f),
            "Dodge" => new Vector2(.754f, .145f),
            "Jump" => new Vector2(.933f, .44f),
            "Special" => new Vector2(.804f, .388f),
            "Interact" => new Vector2(.9f, .18f),
            "Pause" => new Vector2(.945f, .905f),
            _ => Vector2.one * .5f
        };

        static Vector2 LegacyCenter(string action) => action switch
        {
            "Move" => new Vector2(.085f,.145f), "Attack" => new Vector2(.938f,.123f),
            "Dodge" => new Vector2(.827f,.095f), "Jump" => new Vector2(.934f,.287f),
            "Special" => new Vector2(.817f,.26f), "Interact" => new Vector2(.72f,.165f),
            "Pause" => new Vector2(.955f,.932f), _ => Default(action)
        };

        public static float Enlargement(string action) => action switch
        {
            "Move" or "Attack" => 1.35f,
            "Pause" => 1.25f,
            _ => 1.30f
        };

        public float VisualScale(string action) => Read(action).Scale / (legacySizing ? Enlargement(action) : 1);
        public static float Size(string action) => Enlargement(action) * OriginalSize(action);

        static float OriginalSize(string action) => action switch
        {
            "Move" or "Attack" => 106f * 720/540,
            "Jump" or "Dodge" or "Special" => 65f * 720/540,
            "Interact" => 90,
            "Pause" => 74,
            _ => 60
        };

        public Offset Read(string action) => action switch
        {
            "Move" => move, "Attack" => attack, "Dodge" => dodge, "Jump" => jump,
            "Special" => special, "Interact" => interact, "Pause" => pause, _ => default
        };

        void Write(string action, Offset value)
        {
            switch (action)
            {
                case "Move": move = value; break;
                case "Attack": attack = value; break;
                case "Dodge": dodge = value; break;
                case "Jump": jump = value; break;
                case "Special": special = value; break;
                case "Interact": interact = value; break;
                case "Pause": pause = value; break;
            }
        }

        public Vector2 Position(string action)
        {
            var value = Read(action).Position;
            return normalized && float.IsFinite(value.x) && float.IsFinite(value.y) ? value : Default(action);
        }

        public void Move(string action, Vector2 center)
        {
            var value = Read(action);
            value.edgeRelative = false;
            value.x = Mathf.Clamp01(center.x);
            value.y = Mathf.Clamp01(center.y);
            Write(action, value);
            preset = "Custom";
        }

        public void Adjust(string action, float scale, float opacity)
        {
            var value = Read(action);
            value.scale = scale;
            value.opacity = opacity;
            Write(action, value);
            preset = "Custom";
        }

    }

    public sealed class ControlPositionDrag : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IPointerUpHandler, ICanvasRaycastFilter, ICancelHandler
    {
        public string ActionName { get; set; }
        public Action<string> Select { get; set; }
        public Action<string, Vector2> Move { get; set; }
        public RectTransform Hit { get; set; }
        public RectTransform Area { get; set; }
        Vector2 grab;

        int? owner;
        public bool IsRaycastLocationValid(Vector2 point, Camera camera) => FingerControl.Contains(Hit,point,camera);
        public void OnPointerDown(PointerEventData e)
        {
            if(owner.HasValue && owner!=e.pointerId)return;
            owner=e.pointerId;
            Select(ActionName);
        }

        public void OnPointerUp(PointerEventData e){if(owner==e.pointerId)owner=null;}
        public void OnCancel(BaseEventData e)=>owner=null;
        void OnApplicationFocus(bool focused){if(!focused)owner=null;}
        void OnApplicationPause(bool paused){if(paused)owner=null;}
        void OnDisable()=>owner=null;

        public void OnBeginDrag(PointerEventData e)
        {
            if(!owner.HasValue)OnPointerDown(e);
            if(owner!=e.pointerId)return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Area, e.position, e.pressEventCamera, out var point))
                grab = point - (Vector2)Area.InverseTransformPoint(transform.position);
        }

        public void OnDrag(PointerEventData e)
        {
            if (owner!=e.pointerId || !RectTransformUtility.ScreenPointToLocalPointInRectangle(Area, e.position, e.pressEventCamera, out var point)) return;
            Rect bounds = Area.rect;
            Vector2 center = point - grab;
            Move(ActionName, new Vector2((center.x - bounds.xMin) / bounds.width, (center.y - bounds.yMin) / bounds.height));
        }
    }
}
