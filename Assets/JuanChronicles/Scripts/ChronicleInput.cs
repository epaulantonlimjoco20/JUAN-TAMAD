using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AntingAnting
{
    public enum Context { Menu, Map, Stage, Comic }
    public sealed class ChronicleInput : IDisposable
    {
        readonly InputActionAsset actions;
        InputActionMap active;
        InputAction move,aim,fire,jump,dodge,special,interact,back;
        readonly TouchCommands touch=new TouchCommands();
        readonly HashSet<string> pulses=new HashSet<string>();
        Vector2 stick,lastAim,queuedAim;
        public Vector2 Facing { private get; set; } = Vector2.right;
        readonly float holdThreshold,deadZone;
        float shootDownAt;
        bool heldFire,shootEdge;
        Camera aimCamera;
        public void BindAimCamera(Camera camera)
        {
            aimCamera=camera;
            lastAim=Vector2.zero;
        }
        bool locked;
        float releaseAfter;
        public bool Ready=>!locked;
        public Context Context {get;private set;}
        public Vector2 Move => locked?Vector2.zero:Vector2.ClampMagnitude(stick.sqrMagnitude>.01f?stick:Read(move),1);
        public Vector2 Aim
        {
            get
            {
                if(locked)return Vector2.zero;
                var hardware=Read(aim);
                return hardware.sqrMagnitude>.06f?hardware:lastAim;
            }
        }
        public bool Fire => !locked && (heldFire || (fire!=null && fire.IsPressed()));
        public bool JumpHeld => !locked && (touch.Held("Jump") || (jump!=null && jump.IsPressed()));
        static Vector2 Read(InputAction a)=>a==null?Vector2.zero:a.ReadValue<Vector2>();
        public ChronicleInput(InputActionAsset asset, float holdSeconds = .18f, float radiusDeadZone = .18f)
        {
            holdThreshold=Mathf.Max(.01f,holdSeconds);deadZone=Mathf.Clamp(radiusDeadZone,.01f,.95f);
            InputSystem.actions?.Disable();
            actions=UnityEngine.Object.Instantiate(asset);Set(Context.Menu);
        }
        public void Set(Context c)
        {
            active?.Disable(); Clear(); Context=c;active=actions.FindActionMap(c.ToString(),true);
            move=active.FindAction("Move");aim=active.FindAction("Aim");fire=active.FindAction("Attack");jump=active.FindAction("Jump");
            dodge=active.FindAction("Dodge");special=active.FindAction("Special");interact=active.FindAction("Interact");back=active.FindAction("Pause");active.Enable();
        }
        public void Sample()
        {
            if(locked)
            {
                if(Time.unscaledTime<releaseAfter)return;
                // Comic and menu transitions require a release. A held finger from
                // an old view must not lock out new gameplay fingers indefinitely.
                if(Context is Context.Menu or Context.Comic)
                {
                    var ts=Touchscreen.current;
                    if(ts!=null) foreach(var t in ts.touches) if(t.press.isPressed)return;
                    if(Mouse.current!=null && Mouse.current.leftButton.isPressed)return;
                }
                if((fire?.IsPressed()??false)||(jump?.IsPressed()??false)||(interact?.IsPressed()??false)||
                   (back?.IsPressed()??false)||(dodge?.IsPressed()??false)||(special?.IsPressed()??false))return;
                locked=false;
                return;
            }
            CheckHold();
            Capture("Attack",fire);Capture("Jump",jump);Capture("Dodge",dodge);Capture("Special",special);Capture("Interact",interact);Capture("Pause",back);
        }
        void Capture(string id,InputAction a){if(a!=null && a.WasPressedThisFrame())pulses.Add(id);}
        public bool Take(string id)
        {
            if(locked)return false;
            bool hardware=pulses.Remove(id);
            return touch.Take(id) || hardware;
        }
        public bool TakeAttack(out Vector2 lastDrag)
        {
            CheckHold();
            lastDrag=shootEdge?queuedAim:Vector2.zero;
            bool edge=shootEdge;
            shootEdge=false;
            return Take("Attack") || edge;
        }
        void CheckHold()
        {
            if(!heldFire && touch.Held("Attack") && Time.unscaledTime-shootDownAt>=holdThreshold) BeginHeldFire();
        }
        void BeginHeldFire()
        {
            if(heldFire)return;
            heldFire=true;
            QueueShot();
        }
        void QueueShot()
        {
            queuedAim=lastAim==Vector2.zero?Facing:lastAim;
            shootEdge=true;
        }
        public bool TakeCancellation(string id)
        {
            if(!touch.TakeCancellation(id) || pulses.Contains(id))return false;
            var hardware=id=="Jump"?jump:special;
            return hardware==null || !hardware.IsPressed();
        }
        public void Clear(float releaseDelay=0)
        {
            pulses.Clear();touch.Clear();stick=lastAim=queuedAim=Vector2.zero;heldFire=shootEdge=false;
            releaseAfter=Time.unscaledTime+releaseDelay;
            locked=true;
        }
        public bool Down(string name,int pointer)
        {
            if(locked && (Context is Context.Stage or Context.Map))Sample();
            if(locked || !touch.Down(name,pointer))return false;
            if(name=="Attack"){shootDownAt=Time.unscaledTime;heldFire=false;}
            return true;
        }
        public void Drag(string name,int p,Vector2 value)
        {
            if(!touch.Owns(name,p))return;
            if(name=="Move")stick=Vector2.ClampMagnitude(value,1);
            if(name=="Attack" && value.sqrMagnitude>=deadZone*deadZone)
            {
                Vector2 direction=aimCamera?(Vector2)(aimCamera.transform.right*value.x+aimCamera.transform.up*value.y):value;
                if(direction.sqrMagnitude<.0001f)return;
                lastAim=direction.normalized;
                BeginHeldFire();
            }
        }
        public void Up(string name,int p,bool canceled=false)
        {
            if(!touch.Up(name,p,canceled))return;
            if(name=="Move")stick=Vector2.zero;
            if(name=="Attack")
            {
                if(canceled){shootEdge=false;lastAim=queuedAim=Vector2.zero;}
                else if(!heldFire)QueueShot();
                heldFire=false;
            }
        }
        public void Dispose(){active?.Disable();UnityEngine.Object.Destroy(actions);}
    }
}
