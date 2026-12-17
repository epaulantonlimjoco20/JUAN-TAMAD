using System;
using System.Collections.Generic;
using UnityEngine;

namespace AntingAnting
{
    [Serializable] public sealed class Balance
    {
        public int health=3, ordinaryDamage=1, blastDamage=12,burnDamage=1;
        public float aimHoldSeconds=.18f, aimDeadZone=.18f;
        public float speed=6.5f,jumpSpeed=10.6f,gravity=3.1f,coyote=.10f,jumpBuffer=.12f,iframes=.9f,
            dodgeTime=.36f,dodgeCooldown=.75f,dodgeSpeed=7.666667f,shieldTime=5f,shieldCooldown=6f,blastCooldown=16f,
            buffTime=8f,buffCooldown=11f,burnTime=3f,burnInterval=.75f,shotSpeed=17f,blastRadius=3.65f;
    }
    public sealed class JuanActor : MonoBehaviour
    {
        public Rigidbody2D Body {get;private set;} public CapsuleCollider2D Hurtbox {get;private set;}
        public ReelPlayer Art {get;private set;} public int HP=>defense.Health;
        public bool Dead=>HP<=0; public bool Grounded {get;private set;}
        public bool Shielded=>defense.Shield>0; public float Recharge=>cooldown;
        public bool PiercingActive => buff=="piercing" && AutomaticFireActive;
        bool AutomaticFireActive => buffLeft>0;
        public float SpecialTime=>Shielded?defense.Shield:Mathf.Max(0,buffLeft);
        public float SpecialCooldownLength {get;private set;}
        public float DodgeRemaining => Mathf.Max(0,dodgeWait);
        public float DodgeCooldownLength => b.dodgeCooldown;
        public bool ActionsEnabled => !Dead && mode!="retry";
        public bool CanCast => ActionsEnabled && run.Game.Save.medallion && mode=="free" && cooldown<=0;
        public bool CanJump => ActionsEnabled && (Grounded || coyote>0);
        public float JumpFlightDuration => 2*b.jumpSpeed/Mathf.Max(.01f,-Physics2D.gravity.y*Body.gravityScale);
        // Jump uses contact and coyote time. The airborne indicator tracks time to the actual
        // surface beneath the feet, including a shortened jump when the button is released.
        public float TimeToFloor()
        {
            if(CanJump || !ActionsEnabled)return 0;
            int n=Physics2D.Raycast(Foot+Vector2.up*.03f,Vector2.down,floor,contacts,16);
            if(n==0)return 0;
            float g=Mathf.Max(.01f,-Physics2D.gravity.y*Body.gravityScale);
            float v=Body.linearVelocity.y-run.BancaVerticalSpeed;
            float h=Mathf.Max(0,Foot.y-contacts[0].point.y);
            return Mathf.Max(0,(v+Mathf.Sqrt(v*v+2*g*h))/g);
        }
        public Vector2 Foot=>Body.position;
        public Vector2 Center=>Foot+Vector2.up*.82f;
        StageRun run; Balance b; ChronicleInput input; string side="E",mode="free",buff="";
        // Keep the choice across stage reloads and pair each fall with its final drawing.
        static readonly string[] Falls = { null, "juan/FallBack", "juan/Kneel" };
        static readonly string[] Fades = { null, "juan/FadeBack", "juan/FadeKneel" };
        static int nextFall;
        int currentFall;
        Vector2 blastDirection;
        public bool HealOne()=>defense.HealOne(b.health);
        Vector2 aim=Vector2.right,shotAim,shotDrag,poseAim;
        bool shotReleased,automaticSpecialShot;
        float kickAge;
        Vector2 kickDirection;
        // Recovery is visible after the original evasion window closes.
        const float DodgeProtection=.23f;
        float riverDodgeTarget;
        float gait,previousFootX;
        bool trackedFoot;
        const float RunThreshold=.39f;
        float buffer,coyote,dodge,dodgeWait,cooldown,buffLeft,specialBuffer,landing,recoil;
        bool jumped,previousGrounded; int dodgeSign=1;
        readonly RaycastHit2D[] contacts=new RaycastHit2D[8];
        readonly ContactPoint2D[] touching=new ContactPoint2D[8]; ContactFilter2D floor;
        SpriteRenderer jumpShadow;
        Transform drawing;
        public void RideSwell(Vector2 offset, float angle)
        {
            drawing.localPosition = Grounded ? offset : Vector2.zero;
            drawing.localRotation = Grounded ? Quaternion.Euler(0, 0, angle) : Quaternion.identity;
        }
        ReelPlayer halo; JuanDefense defense;
        public void Prepare(StageRun r,Vector2 where,bool retrying=false)
        {
            run=r;b=r.Balance;input=r.Input;input.Facing=Vector2.right;defense=new JuanDefense(b.health,b.iframes);transform.position=where;gameObject.layer=StageRun.PlayerLayer;
            Body=GetComponent<Rigidbody2D>();if(!Body)Body=gameObject.AddComponent<Rigidbody2D>();
            Body.bodyType=RigidbodyType2D.Dynamic;Body.gravityScale=b.gravity;Body.freezeRotation=true;Body.interpolation=RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
            Hurtbox=GetComponent<CapsuleCollider2D>();if(!Hurtbox)Hurtbox=gameObject.AddComponent<CapsuleCollider2D>();
            Hurtbox.size=new Vector2(.65f,1.63f);Hurtbox.offset=new Vector2(0,.815f);Hurtbox.sharedMaterial=r.Grip;
            floor=new ContactFilter2D();floor.SetLayerMask(1<<StageRun.WorldLayer);floor.useTriggers=false;
            drawing=new GameObject("Juan artwork").transform;drawing.SetParent(transform,false);
            Art=new ReelPlayer(drawing,12);Art.Size=1.055f;Art.Marker+=Event;
            Art.renderer.sharedMaterial=Illustrations.BurningInk;
            jumpShadow=Illustrations.Place(transform,"Terrain/contact",Vector2.zero,new Vector2(.85f,.15f),7);
            jumpShadow.enabled=false;
            mode=retrying?"retry":"free";Art.Play(retrying?"juan/retry_E":"juan/idle_E");
            var anchor=new GameObject("Anting-Anting halo").transform;anchor.SetParent(transform,false);anchor.localPosition=Vector2.up*.9f;
            halo=new ReelPlayer(anchor,15);halo.renderer.enabled=false;
            halo.renderer.color=new Color(1,.96f,.77f,.66f);
        }
        bool Ground()
        {
            int count=Hurtbox.GetContacts(floor,touching);
            for(int i=0;i<count;i++)
                if(touching[i].normal.y>.65f && Mathf.Abs(touching[i].point.y-Foot.y)<.16f)return true;
            for(int side=-1;side<=1;side++)
            {
                var origin=Foot+new Vector2(side*.16f,.08f);
                count=Physics2D.Raycast(origin,Vector2.down,floor,contacts,.15f);
                for(int i=0;i<count;i++)
                    if(contacts[i].distance>.001f && contacts[i].normal.y>.65f)return true;
            }
            return false;
        }
        public void Tick(float dt)
        {
            float travel=trackedFoot?Foot.x-previousFootX:0f;
            previousFootX=Foot.x;
            trackedFoot=true;
            if(Dead)
            {
                jumpShadow.enabled=false;
                Art.Tick(dt);
                if(Art.Done && mode=="death")
                {
                    mode="disappear";
                    Art.CastArt=Fades[currentFall];
                    Art.Play("juan/disappear_"+side);
                }
                else if(Art.Done && mode=="disappear"){mode="lost";run.Defeat();}
                return;
            }
            if(mode=="retry"){Art.Tick(dt);return;}
            dodgeWait-=dt;
            dodge=Mathf.Max(0f,dodge-dt);
            if(dodge<.000001f)dodge=0f;
            cooldown=Mathf.Max(0,cooldown-dt);specialBuffer-=dt;landing-=dt;
            if(buffLeft>0 && (buffLeft-=dt)<=0)buff="";
            if(defense.Tick(dt))BreakShield();
            if(halo.renderer.enabled){halo.Tick(dt);if(halo.Done)halo.renderer.enabled=false;}
            Art.Tint(defense.Invulnerability>0 && !run.Game.Prefs.reducedMotion?new Color(1,.84f,.74f,.8f):Color.white);
            Grounded=Body.linearVelocity.y-run.BancaVerticalSpeed<=.15f && Ground();
            if(Grounded && !previousGrounded)landing=.14f; previousGrounded=Grounded;
            coyote=Grounded?b.coyote:coyote-dt;
            if(input.TakeCancellation("Jump"))buffer=0;
            if(input.TakeCancellation("Special"))specialBuffer=0;
            if(input.Take("Jump"))buffer=b.jumpBuffer;else buffer-=dt;
            var move=input.Move;
            if(Mathf.Abs(move.x)<=.1f)move.x=0;
            if(move.x!=0)side=move.x>0?"E":"W";
            input.Facing=side=="E"?Vector2.right:Vector2.left;
            if(input.Take("Dodge") && dodgeWait<=0)
            {
                run.Sound("evade");
                dodge=b.dodgeTime;dodgeWait=b.dodgeCooldown;dodgeSign=side=="E"?1:-1;
                riverDodgeTarget=dodgeSign*.72f;
            }
            // Only apply the remaining travel on a partial final physics step.
            float slideSpeed=b.dodgeSpeed*Mathf.Clamp01(dodge/Mathf.Max(dt,.000001f));
            var v=Body.linearVelocity;
            if(run.Index==2)
            {
                float deckOffset=Foot.x-run.BancaCenter;
                float step=dodge>0 ? Mathf.Clamp(riverDodgeTarget-deckOffset,-slideSpeed*dt,slideSpeed*dt) : 0;
                v.x=step/dt+recoil;
                if(Grounded && Mathf.Abs(recoil)<.01f && Mathf.Abs(deckOffset)>.83f)
                    v.x=Mathf.Clamp(-deckOffset*8,-b.speed,b.speed);
            }
            else v.x=(dodge>0?dodgeSign*slideSpeed:move.x*b.speed)+recoil;
            recoil=Mathf.MoveTowards(recoil,0,dt*16);
            if(buffer>0 && coyote>0){v.y=b.jumpSpeed;buffer=coyote=0;Grounded=false;jumped=true;run.Sound("jump");}
            if(jumped && !input.JumpHeld && v.y>0){v.y*=.48f;jumped=false;}
            if(v.y<=0)jumped=false;
            if(Foot.x<run.Left+.32f && v.x<0 || Foot.x>run.PlayerRight-.32f && v.x>0)v.x=0;
            Body.linearVelocity=v;
            DrawJumpShadow();
            Vector2 liveAim=input.Aim;
            if(liveAim.sqrMagnitude>.065f)liveAim.Normalize();else liveAim=Vector2.zero;
            aim=liveAim==Vector2.zero?(side=="E"?Vector2.right:Vector2.left):liveAim;
            bool pressedFire=input.TakeAttack(out Vector2 lastDrag);
            Vector2 explicitAim=liveAim!=Vector2.zero?liveAim:lastDrag;
            if(input.Take("Special") && cooldown<=0)specialBuffer=.55f;
            // A complete tap may fall between physics ticks. Consume its edge once even during recovery.
            bool heldFire=input.Fire;
            bool repeatFire=heldFire || AutomaticFireActive;
            bool fireRequested=pressedFire || repeatFire;
            if(run.Index==2)move.x=0;
            Art.PosePhase=-1;
            Art.CyclePose=false;
            if(mode=="free")Art.CastArt=null;
            if(mode=="free" && run.Game.Save.medallion)
            {
                if(specialBuffer>0 && cooldown<=0)
                {
                    specialBuffer=0;mode="cast";
                    blastDirection=aim;
                    string castSide=Mathf.Abs(aim.x)>.05f?(aim.x>0?"E":"W"):side;
                    if(run.Game.Save.equipped=="big_blast")
                    {
                        string dir=Illustrations.Direction(blastDirection);
                        Art.CastArt=dir=="N"?"juan/blast_pose_-90":dir=="S"?"juan/blast_pose_90":
                            dir=="NE" || dir=="NW"?"juan/blast_pose_-45":
                            dir=="SE" || dir=="SW"?"juan/blast_pose_45":null;
                    }
                    Art.Play(Illustrations.Key("juan",run.Game.Save.equipped+"_cast",castSide));
                }
                else if(fireRequested)
                {
                    mode="shot";shotReleased=false;
                    automaticSpecialShot=AutomaticFireActive && !pressedFire && !heldFire;
                    shotDrag=explicitAim==Vector2.zero?aim:explicitAim;if(!Art.Clip.id.StartsWith("juan/shoot_",StringComparison.Ordinal))poseAim=Vector2.zero;
                    UpdateShotAim(explicitAim);
                    bool heldRepeat= Art.Clip.id.StartsWith("juan/shoot_",StringComparison.Ordinal);
                    DrawShot(move.x,true,heldRepeat);
                }
            }
            if(mode=="shot")
            {
                // Keep the follow-through responsive without redirecting the released bolt.
                if(!shotReleased || liveAim!=Vector2.zero)UpdateShotAim(explicitAim);
                DrawShot(move.x,false);
            }
            if(mode=="free")
                Art.Pose(Illustrations.Key("juan",MovePose(move),dodge>0?(dodgeSign>0?"E":"W"):side));
            if(mode=="free" || mode=="shot")
            {
                if(dodge>0)Art.PosePhase=Mathf.Clamp01(1-(dodge-dt)/Mathf.Max(.001f,b.dodgeTime));
                else if(mode=="free" && !Grounded && v.y< -2.5f)
                    Art.PosePhase=Mathf.InverseLerp(-2.5f,-Mathf.Max(3f,b.jumpSpeed),v.y);
                else if(mode=="free" && !Grounded && Mathf.Abs(v.y)<=2.5f)
                    Art.PosePhase=Mathf.InverseLerp(2.5f,-2.5f,v.y);
                else if(mode=="free" && Grounded && landing>0)
                    Art.PosePhase=Mathf.Clamp01(1-(landing-dt)/.14f);
                else if(Grounded && Mathf.Abs(move.x)>.1f)
                {
                    bool running=Mathf.Abs(move.x)>RunThreshold;
                    // Travel in the physics step drives heel contact, including reverse fire.
                    float distance=Mathf.Clamp(travel,-b.speed*dt,b.speed*dt);
                    // Keep the planted foot under the same world point during support.
                    // These are heel-to-heel cycle distances in the source drawings.
                    float stride=(running?530f:212f)*.00586f*Art.Size;
                    float phaseStep=Mathf.Abs(distance)/stride;
                    bool west=mode=="shot"?(Mathf.Abs(poseAim.x)<.1f?side=="W":poseAim.x<0):side=="W";
                    gait=Mathf.Repeat(gait+((west==(distance<0))?phaseStep:-phaseStep),1);
                    Art.PosePhase=gait;
                    Art.CyclePose=true;
                }
                else if(Grounded)gait=0;
            }
            if(mode=="shot" && shotReleased)kickAge+=dt;
            Art.Tick(dt);
            if(mode=="shot" && shotReleased && kickAge<=.16f)
            {
                // Restore the registered sprite position before applying a visual-only kick.
                Art.ShowFrame(Art.Frame);
                float amount=kickAge<.04f ? kickAge/.04f :
                    1f-Mathf.SmoothStep(0f,1f,(kickAge-.04f)/.10f);
                Art.OffsetArtwork(-(Vector3)kickDirection*(.045f*Art.Size*amount));
            }
            if(mode!="free" && Art.Done){mode="free";Art.Mirror=false;Art.CastArt=null;}
        }
        void UpdateShotAim(Vector2 explicitAim)
        {
            if(explicitAim!=Vector2.zero)shotDrag=explicitAim;
            shotAim=shotDrag==Vector2.zero?aim:shotDrag;
            // Keep the arm steady near a boundary between adjacent drawings.
            if(Vector2.Dot(shotAim,poseAim)<.89f)
            {
                float angle=Mathf.Round(Mathf.Atan2(shotAim.y,shotAim.x)*4/Mathf.PI)*Mathf.PI/4;
                poseAim=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
        }
        void DrawShot(float move,bool start,bool heldRepeat=false)
        {
            string action=dodge>0?"shoot_dodge":!Grounded?"shoot_jump":Mathf.Abs(move)>RunThreshold?"shoot_run":Mathf.Abs(move)>.1f?"shoot_walk":"shoot_stand";
            string direction=Illustrations.Direction(poseAim);
            string clip=Illustrations.Key("juan",action,direction);
            bool mirrored=Art.Mirror;
            Art.Mirror=(direction=="N" || direction=="S") && side=="W";
            // A held shot keeps its raised-arm drawing during the first timing frame of the next cast.
            if(start)Art.Play(clip,heldRepeat?1:0);
            else if(Art.Clip.id!=clip)Art.Reskin(clip);
            else if(mirrored!=Art.Mirror)Art.ShowFrame(Art.Frame);
        }
        string MovePose(Vector2 move)
        {
            if(dodge>0)return "dodge";
            if(!Grounded)return Body.linearVelocity.y>2.5f?"jump_takeoff":Body.linearVelocity.y< -2.5f?"fall":"jump_apex";
            if(landing>0)return "land";
            if(move.y<-.55f && Mathf.Abs(move.x)<.22f)return "crouch";
            return Mathf.Abs(move.x)>RunThreshold?"run":Mathf.Abs(move.x)>.1f?"walk":"idle";
        }
        void DrawJumpShadow()
        {
            if(Grounded){jumpShadow.enabled=false;return;}
            int count=Physics2D.Raycast(Foot+Vector2.up*.04f,Vector2.down,floor,contacts,3.1f);
            jumpShadow.enabled=count>0;
            if(count==0)return;
            var floorHit=contacts[0];
            jumpShadow.transform.position=floorHit.point+Vector2.up*.025f;
            jumpShadow.color=new Color(.10f,.07f,.11f,Mathf.Lerp(.71f,.28f,floorHit.distance/3.1f));
        }
        void Event(string marker,Cel f)
        {
            if(Dead)return;
            if(marker=="return_control" && mode=="retry"){mode="free";input.Clear();return;}
            if(marker=="release_shot")
            {
                shotReleased=true; kickAge=0; kickDirection=Vector2.zero;
                if(automaticSpecialShot && !AutomaticFireActive)return;
                string art=buff=="piercing"?"piercing_bolt":buff=="burning"?"burning_bolt":"lazy_blast";
                kickDirection=shotAim.normalized;
                Vector2 fingertip=Art.Socket(f);
                run.Bolts.FirePlayer(fingertip,shotAim*b.shotSpeed,"juan/"+art+"_E",buff,b.ordinaryDamage);
                run.FlashShot(fingertip);
                run.Sound("shot");
            }
            else if(marker=="shield_start")
            {
                defense.RaiseShield(b.shieldTime);cooldown=SpecialCooldownLength=b.shieldCooldown;
                halo.Play("juan/shield_hold");halo.renderer.enabled=true;run.Sound("shield");
                if(run.Index==0)run.QueueDialogue("bayan-shield");
            }
            else if(marker=="spawn_big_blast")
            {cooldown=SpecialCooldownLength=b.blastCooldown;run.Bolts.BigBlast(Art.Socket(f),blastDirection);run.Sound("blast");run.Shake(.055f);}
            else if(marker=="piercing_start" || marker=="burning_start")
            {buff=marker=="piercing_start"?"piercing":"burning";buffLeft=b.buffTime;cooldown=SpecialCooldownLength=b.buffCooldown;run.Sound(buff=="burning"?"flame":"piercing");}
        }
        void BreakShield(){halo.Play("juan/shield_break");halo.renderer.enabled=true;}
        public void ClearCommands(){buffer=specialBuffer=0;}
        public void Hit(long attack,int amount,bool environmentalDeath=false,float push=0)
        {
            bool evading=dodge>0 && b.dodgeTime-dodge<DodgeProtection;
            var result=defense.Receive(attack,amount,evading,environmentalDeath);
            if(result==HitResult.Ignored)return;
            if(result==HitResult.Blocked){run.Sound("impact");BreakShield();return;}
            run.Shake(.10f);run.Sound("thud");
            Art.Mirror=false;Art.PosePhase=-1;Art.CyclePose=false;Art.CastArt=null;
            Art.Tint(Color.white);
            if(Dead)
            {
                mode="death";buffLeft=0;buff="";halo.renderer.enabled=false;
                currentFall=nextFall;
                nextFall=(nextFall+1)%Falls.Length;
                Art.CastArt=Falls[currentFall];
                Art.Play("juan/death_"+side);
                Body.linearVelocity=Vector2.zero;Body.simulated=false;input.Clear();ClearCommands();run.PlayerFell();
            }
            else {dodge=0;recoil=push;mode="hurt";Art.Play("juan/hurt_"+side);}
        }
    }
}
