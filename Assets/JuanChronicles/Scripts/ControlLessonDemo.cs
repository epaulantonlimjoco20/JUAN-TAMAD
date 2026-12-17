using UnityEngine;
using UnityEngine.UI;

namespace AntingAnting
{
    // A menu-local playback of the same cels, registration and release events as the player.
    // It ticks while the campaign is paused and never sends commands to the live actor.
    public sealed class ControlLessonDemo : MonoBehaviour
    {
        const float PixelsPerUnit=74;
        sealed class Drawing
        {
            public readonly Image image;
            public readonly ReelClock clock=new ReelClock();
            public Reel clip;
            public Vector2 origin;
            public bool flipped;
            public Drawing(RectTransform area,string name)
            {
                image=ChronicleUI.Background(ChronicleUI.At(area,name,Vector2.one*.5f,0,0,1,1),Color.white);
                clock.Draw+=i=>Draw(clip.frames[i]);
            }
            void Draw(Cel frame)
            {
                var rect=image.rectTransform;
                image.sprite=Illustrations.SpriteFor(frame);
                rect.sizeDelta=new Vector2(frame.worldW,frame.worldH)*PixelsPerUnit;
                rect.pivot=new Vector2(Mathf.Clamp01(frame.px),Mathf.Clamp01(frame.py));
            }
            public void Pose(string id)
            {
                if(clip!=null && clip.id==id)return;
                Play(id);
            }
            public void Play(string id)
            {
                clip=Illustrations.Clip(id);
                image.enabled=true;
                clock.Play(clip);
            }
            public void Tick(float dt)
            {
                clock.Tick(dt);
                var f=clip.frames[clock.Frame];
                var offset=new Vector2(f.dx+(Mathf.Clamp01(f.px)-f.px)*f.worldW,f.dy+(Mathf.Clamp01(f.py)-f.py)*f.worldH);
                if(flipped)offset.x=-offset.x;
                image.rectTransform.anchoredPosition=origin+offset*PixelsPerUnit;
                image.rectTransform.localScale=new Vector3(flipped?-1:1,1,1);
            }
        }

        Drawing hero,fx;
        GameObject pauseCard;
        Balance balance;
        string ability,action,shot,cast;
        float castLength;
        float elapsed,effectAge;
        Vector2 effectStart;
        bool projectile;

        public void Prepare(RectTransform area,string equipped,Balance tuning,GameObject pause)
        {
            ability=equipped;balance=tuning;pauseCard=pause;
            cast=Illustrations.Key("juan",ability+"_cast","E");castLength=Illustrations.Clip(cast).length;
            area.gameObject.AddComponent<RectMask2D>();
            hero=new Drawing(area,"Juan demonstration");
            fx=new Drawing(area,"Ability effect");fx.image.enabled=false;
            hero.clock.Marker+=OnMarker;
        }

        public void Show(string name)
        {
            action=name;elapsed=0;
            shot="juan/lazy_blast_E";hero.flipped=false;
            hero.origin=new Vector2(-95,-105);
            hero.Play("juan/idle_E");
            fx.image.enabled=false;pauseCard.SetActive(false);
            Tick(0);
        }

        void OnMarker(string marker)
        {
            var frame=hero.clip.frames[hero.clock.Frame];
            var hand=hero.origin+new Vector2(frame.sx,frame.sy)*PixelsPerUnit;
            switch(marker)
            {
                case "release_shot": StartEffect(shot,hand,true);break;
                case "shield_start": StartEffect("juan/shield_hold",hero.origin+Vector2.up*72,false);break;
                case "spawn_big_blast": StartEffect("juan/big_explosion",hand,false);break;
                case "piercing_start": shot="juan/piercing_bolt_E";break;
                case "burning_start": shot="juan/burning_bolt_E";break;
            }
        }

        void StartEffect(string id,Vector2 pos,bool moving)
        {
            fx.Play(id);effectStart=pos;effectAge=0;projectile=moving;
        }

        void Update(){if(action!=null)Tick(Time.unscaledDeltaTime);}
        void Tick(float dt)
        {
            elapsed+=dt;
            if(elapsed>=3.2f){Show(action);return;}
            float t=elapsed-.35f;
            string pose="juan/idle_E";
            hero.origin=new Vector2(-95,-105);
            switch(action)
            {
                case "Move":
                    hero.flipped=t>1.25f;
                    hero.origin.x+=Mathf.PingPong(Mathf.Max(0,t)*118,147.5f);
                    pose="juan/walk_E";break;
                case "Jump":
                    float gravity=-Physics2D.gravity.y*balance.gravity;
                    float flight=2*balance.jumpSpeed/gravity;
                    if(t>=0 && t<flight)
                    {
                        hero.origin.y+=(balance.jumpSpeed*t-.5f*gravity*t*t)*PixelsPerUnit;
                        float vy=balance.jumpSpeed-gravity*t;
                        pose=vy>2.5f?"juan/jump_takeoff_E":vy< -2.5f?"juan/fall_E":"juan/jump_apex_E";
                    }
                    else if(t>=flight && t<flight+.22f)pose="juan/land_E";
                    break;
                case "Attack":
                    if(t>=0 && (t<.45f || t>=1.2f && t<1.65f))pose="juan/shoot_stand_E";
                    break;
                case "Dodge":
                    hero.origin.x+=Mathf.Clamp(t,0,balance.dodgeTime)*balance.dodgeSpeed*PixelsPerUnit;
                    if(t>=0 && t<balance.dodgeTime)pose="juan/dodge_E";
                    break;
                case "Special":
                    if(t>=0 && t<castLength)pose=cast;
                    else if((ability=="piercing" || ability=="burning") && t>=castLength+.12f &&
                        Mathf.Repeat(t-castLength-.12f,.56f)<.46f)
                        pose="juan/shoot_stand_E";
                    break;
                case "Pause":
                    bool paused=t>=.4f && t<2.1f;
                    pauseCard.SetActive(paused);
                    if(paused){pauseCard.transform.SetAsLastSibling();return;}
                    pose="juan/walk_E";
                    hero.origin.x+=65*(t<.4f?Mathf.Max(0,t):t-1.7f);
                    break;
            }
            hero.Pose(pose);hero.Tick(dt);
            if(!fx.image.enabled)return;
            effectAge+=dt;
            fx.origin=effectStart+(projectile?Vector2.right*(balance.shotSpeed*PixelsPerUnit*effectAge):Vector2.zero);
            fx.Tick(dt);
            if(projectile?fx.origin.x>350:fx.clip.loop?effectAge>1.3f:fx.clock.Done)fx.image.enabled=false;
        }
    }
}
