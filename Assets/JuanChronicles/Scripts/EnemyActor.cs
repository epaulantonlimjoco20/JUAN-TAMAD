using System;
using UnityEngine;

namespace AntingAnting
{
    public sealed class EnemyActor : MonoBehaviour
    {
        enum State { Arrive, Roam, Attack, Hurt, Charge, FirstCollapse, Revive, Death, Fade, Gone }
        StageRun run; State state; ReelPlayer art; CapsuleCollider2D target; SpriteRenderer shadow;
        string actor,move="",idle,walk,hurt,death,fade,dir="W",clipName="";
        Vector2 home,velocity; float age,rest,armor,deathY,settledY,wardX,wardY,chargeTime;
        readonly BurnStatus burn=new BurnStatus();
        MaterialPropertyBlock burnProperties;
        static readonly int burnStrength=Shader.PropertyToID("_BurnStrength");
        int sequence,maximum,releases; bool flying,water,left,wardVisible;
        Pattern pattern; long cast; readonly AttackTimeline attackTrack=new AttackTimeline();
        public int SpawnId {get;private set;}
        BossLives lives;
        Vector2 contactOffset,chargeOrigin;
        float chargeDuration,burrowExit;
        SpriteRenderer waterRipple;
        bool pounce,burrowing,reinforceOnRecovery;
        public int HP {get;private set;} public bool Boss {get;private set;}
        public string Kind=>actor;
        public bool Finished=>state==State.Gone;
        public bool Targetable=>state==State.Roam || state==State.Attack || state==State.Hurt || state==State.Charge;
        public bool Hittable => Targetable && target.enabled && !burrowing;
        public bool ConversationWindow => state == State.Roam && rest > .22f;
        public bool Attacking => state==State.Attack || state==State.Charge;
        public bool OccupiesEncounterSlot=>state==State.Arrive || Targetable;
        public string Bar=>Boss?Campaign.BossNames[run.Index]+"   "+PhaseName()+"   "+HP+" / "+maximum:"";
        public string HudName => Campaign.BossNames[run.Index];
        public float HealthFraction => maximum > 0 ? (float)HP / maximum : 0;
        public Vector2 Foot=>transform.position;
        public Vector2 Center=>target.bounds.center;
        static readonly string[][] Basic={
            new[]{"aim_spit","tongue-lash"},new[]{"aim_pounce"},new[]{"aim_cast","drop"},
            new[]{"aim_ground_bolt","claw_lunge"},new[]{"aim_air_bolt","swoop"},new[]{"dart","flock_dive"},new[]{"ambush","burrow"},
            new[]{"water_spit","claw"},new[]{"barb_spit","swoop"},new[]{"siren_call","undertow"}};
        static readonly string[][] Village={new[]{"charge-start","stomp","aim_kick"},new[]{"vanish","aim_fire-throw","decoy","stomp"},new[]{"fury-stomp","charge-start","aim_kick","aim_fire-throw"}};
        static readonly string[][] Forest={new[]{"aim_kapre_rock","arm_sweep","stomp"},new[]{"aim_kapre_smoke","smoke_screen","smoke_feint","summon","blow_smoke"},new[]{"aim_kapre_heavy","heavy_stomp"}};
        static readonly string[][] River={new[]{"bite","water_volley","tail_sweep","tidal_wave"},new[]{"eclipse","crescent_barrage","shoulder_check","summon"},new[]{"roar","flood","swallow","body_slam","rush"}};
        static readonly string[] First={"curse_bolt","thorn_stitch","ritual_channel","warding_eye"};
        static readonly string[] Second={"crescent_volley","eclipse_comet","seal_break","sealburst"};
        static readonly string[] Normal={"v_tiktik","v_tiyanak","v_manananggal","f_aswang","f_flying_aswang","f_forest_tiktik","f_duwende","r_shokoy","r_flying_aswang","r_sirena"};
        static readonly string[] PhaseTitles={"Stampede","Forest Trickster","Wild Fury","Tree Guardian","Smoke of the Kapre","Burning Forest","River Serpent","Moon Eater","Devouring Darkness"};
        int Phase=>HP>maximum*2/3?0:HP>maximum/3?1:2;
        string PhaseName()=>run.Index==3?(actor=="eclipse"?"Eclipse":"First form"):PhaseTitles[run.Index*3+Phase];
        public static bool IsFlyer(string kind)=>kind=="v_tiktik" || kind=="v_manananggal" || kind=="f_flying_aswang" || kind=="f_forest_tiktik" || kind=="r_flying_aswang";
        public static bool IsSwimmer(string kind)=>kind=="r_shokoy" || kind=="r_sirena";
        public static float ReadabilityScale(string kind) => kind switch
        {
            "v_tiktik" => 1.11f,
            "v_tiyanak" => 1.23f,
            "v_manananggal" => 1.12f,
            "v_tikbalang" => 1.04f,
            "f_aswang" => 1.19f,
            "f_flying_aswang" => 1.14f,
            "f_forest_tiktik" => 1.36f,
            "f_duwende" => 1.32f,
            "r_shokoy" => 1.30f,
            "r_flying_aswang" => 1.44f,
            "r_sirena" => 1.37f,
            "r_bakunawa" => 1.91f,
            "mangkukulam" or "eclipse" => 1.23f,
            _ => 1f
        };
        public static void OrdinaryHurtbox(string kind,out Vector2 size,out Vector2 center)
        {
            float h=kind=="f_duwende"?.8f:kind=="f_forest_tiktik"?.75f:1.45f;
            size=kind=="r_flying_aswang"?new Vector2(1.1f,.85f):new Vector2(.68f,h);
            center=new Vector2(0,IsFlyer(kind)?0:IsSwimmer(kind)?.40f:h*.5f);
            if(kind=="r_sirena"){size=new Vector2(1.0f,.72f);center=Vector2.up*.36f;}
            if(kind=="r_shokoy")center=Vector2.up*.72f;
        }
        public void Prepare(StageRun r,string kind,Vector2 position,bool isBoss,int spawnId,float size=1)
        {
            run=r;actor=kind;Boss=isBoss;SpawnId=spawnId;home=position;transform.position=position;
            float scale = size * ReadabilityScale(kind);
            transform.localScale=new Vector3(scale,scale,1);
            gameObject.layer=StageRun.EnemyLayer;name=kind;rest=Boss?1.3f:.75f;
            target=GetComponent<CapsuleCollider2D>()??gameObject.AddComponent<CapsuleCollider2D>();target.isTrigger=true;
            flying=IsFlyer(kind);
            water=kind.StartsWith("r_",StringComparison.Ordinal) && !flying;
            idle="idle";walk="idle";hurt="hurt";death="death";fade="disappear";
            switch(kind)
            {
                case "v_tiktik":case "v_manananggal":walk="flight";hurt="hit";break;
                case "v_tiyanak":walk="hop";hurt="hit";break;
                case "v_tikbalang":hurt="hit";break;
                case "f_aswang":walk="prowl";break;
                case "f_flying_aswang":walk=idle="flight";break;
                case "f_forest_tiktik":walk=idle="flock_flight";break;
                case "f_duwende":walk="scuttle";break;
                case "f_kapre":walk="walk";break;
                case "r_shokoy":idle="stand";walk="wade";death="sink";fade="";break;
                case "r_flying_aswang":idle="hover";walk="patrol";death="defeat";fade="";break;
                case "r_sirena":idle="lure";walk="swim";death="defeat";fade="";break;
                case "r_bakunawa":idle=walk="coil";death="defeat";fade="";break;
                case "mangkukulam":walk="move";break;
            }
            maximum=HP=Boss?(run.Index==3?Illustrations.Book.firstHP:run.Config.bossHealth):(run.Index==3?4:3);
            if(kind=="mangkukulam")lives=new BossLives(maximum,Illustrations.Book.eclipseHP);
            OrdinaryHurtbox(kind,out var bodySize,out var bodyCenter);
            if(Boss)
            {
                float h=kind=="mangkukulam"?2f:4.5f;
                bodySize=kind=="r_bakunawa"?new Vector2(3.35f,3.7f):new Vector2(h*.59f,h);
                bodyCenter=Vector2.up*(kind=="r_bakunawa"?1.60f:h*.5f);
            }
            target.direction=bodySize.x>bodySize.y?CapsuleDirection2D.Horizontal:CapsuleDirection2D.Vertical;
            target.size=bodySize;target.offset=bodyCenter;
            art=new ReelPlayer(transform,Boss?10:9);art.Marker+=OnEvent;
            art.Size=Boss?1:1.14f;
            if((kind=="r_sirena" || kind=="r_bakunawa") && run.Index==2)
            {
                art.renderer.maskInteraction=SpriteMaskInteraction.VisibleOutsideMask;
                waterRipple=Illustrations.Renderer(transform,Boss?"Bakunawa waterline":"Sirena waterline",13);
                waterRipple.sprite=SceneryMarks.Stroke;
                waterRipple.transform.localScale=Boss?new Vector3(3.65f,.34f,1):new Vector3(1.57f,.23f,1);
                waterRipple.color=new Color(.73f,.94f,1,.48f);
            }
            shadow=Illustrations.Place(transform,"Terrain/contact",Vector2.zero,new Vector2(Boss?2.2f:1.0f,.2f),3);
            shadow.color=new Color(.2f,.1f,.13f,.45f);shadow.enabled=!flying && !water;
            Face();
            string arrival=kind=="r_bakunawa" || kind=="v_tiyanak"?"emerge":
                kind=="r_shokoy"?"rise":kind=="f_kapre"?"intro":null;
            state=arrival==null?State.Roam:State.Arrive;
            Play(arrival??idle);
            if (water) run.Splash(Foot.x, Boss ? 1.9f : .82f);
        }
        bool IsRiver=>actor.StartsWith("r_",StringComparison.Ordinal);
        bool HasRiverPoses=>actor=="r_flying_aswang" || actor=="r_bakunawa";
        void Face()
        {
            float side=run.Juan.Center.x-Foot.x;
            if(!HasRiverPoses || Mathf.Abs(side)>.45f)left=side<0;
            if(HasRiverPoses && state==State.Roam && art.Clip!=null && !art.Clip.id.EndsWith("_FRONT",StringComparison.Ordinal)
                && art.Mirror==left)
            {
                art.Mirror=!left;
                art.ShowFrame(art.Frame);
            }
            if (actor == "r_bakunawa")
                target.offset = new Vector2(left ? -.25f : .25f, 1.6f);
            // Grounded characters aim from their torso. Airborne packs anchor near the torso.
            Vector2 torso=Foot+Vector2.up*(flying?0:Boss && run.Index==1?3.1f:Boss && run.Index==3?1.25f:.7f);
            if(Illustrations.AimSources.TryGetValue(run.Index==3 && Boss?actor:move,out var spec))torso=Foot+new Vector2(spec.x,spec.y);
            dir=Illustrations.Direction(run.Juan.Center-(Foot+(torso-Foot)*transform.localScale.y));
        }
        string Full(string action)
        {
            if(actor=="r_bakunawa" && (action=="emerge" || action=="roar" || action=="eclipse" || action=="summon"))
                return Illustrations.Key(actor,action,"FRONT");
            if(HasRiverPoses)return Illustrations.Key(actor,action,"W");
            if(IsRiver)return Illustrations.Key(actor,action,left?"W":"E");
            if(action.StartsWith("aim_",StringComparison.Ordinal))return Illustrations.Key(actor,action,dir);
            return Illustrations.Key(actor,action);
        }
        void Play(string action)
        {
            clipName=action;
            bool baked=action.StartsWith("aim_",StringComparison.Ordinal) || action=="aim" || IsRiver;
            string clip=action=="aim"?Illustrations.Key(actor,"aim",dir):Full(action);
            art.Mirror=HasRiverPoses ? !left && !clip.EndsWith("_FRONT",StringComparison.Ordinal)
                : !baked && (actor.StartsWith("v_",StringComparison.Ordinal)?!left:left);
            art.RegistrationY=!baked && action!=death && action!=fade?FlightRegistration:0;
            art.CastArt=action=="aim" && pattern!=null ? actor+"/spell_"+pattern.id : null;
            art.CastProgress=0;
            art.Play(clip);
        }
        float FlightRegistration=>actor=="v_tiktik"?-1.25f:actor=="v_manananggal"?-1.34f:0;
        bool arrivalHeard;
        public void Tick(float dt)
        {
            if(!arrivalHeard && !Boss && OccupiesEncounterSlot && Mathf.Abs(Foot.x-run.Juan.Foot.x)<7.5f)
            {
                arrivalHeard=true;
                run.Game.Audio.Creature(actor,false);
            }
            if(Finished)return;
            age+=dt;armor-=dt;
            if(state==State.Charge || pounce)
            {
                chargeTime=Mathf.Max(0,chargeTime-dt);
                if(pounce)
                {
                    // Hurt and death cancel the claw strike, while the body finishes its arc.
                    float height=chargeTime>0 ? .86f*Mathf.Sin(Mathf.PI*(1-chargeTime/chargeDuration)) : 0;
                    transform.position=new Vector2(Foot.x,chargeOrigin.y+height);
                    pounce=chargeTime>0;
                }
            }
            if(waterRipple)
            {
                bool atWater=state!=State.Death && state!=State.Fade && state!=State.Gone;
                waterRipple.enabled=atWater;
                waterRipple.transform.position=new Vector2(Foot.x,run.RiverSurface);
                float shimmer=run.Game.Prefs.reducedMotion?0:Mathf.Sin(Time.time*3.4f)*.08f;
                waterRipple.color=new Color(.73f,.94f,1,.40f+shimmer);
            }
            if(state==State.Arrive)
            {
                art.Tick(dt);
                if(art.Done)Rest(Boss?.9f:.45f);
                return;
            }
            if(Targetable && burn.Active)
            {
                int ticks=burn.Advance(dt);
                for(int i=0;i<ticks && Targetable;i++)Damage(run.Balance.burnDamage,false,true);
                ApplyBurnInk();
            }
            if(!Targetable){LifeTick(dt);return;}
            if(state==State.Hurt){art.Tick(dt);if(art.Done && !pounce)Rest(.35f);return;}
            if(state==State.Charge)
            {
                var p=Foot+velocity*dt;p.x=Mathf.Clamp(p.x,run.Left+.8f,run.Right-.8f);
                bool isBakunawa=actor=="r_bakunawa";
                if(isBakunawa)p.x=run.BakunawaChargeX(p.x);
                if(!flying && !water && !run.HasFloor(p.x,chargeOrigin.y))p.x=Foot.x;
                if(flying)p.y=Mathf.Max(.85f,p.y);
                transform.position=p;
                Vector2 contact=p+contactOffset;
                if(isBakunawa)contact=new Vector2(p.x-3.45f,run.RiverSurface+.9f);
                float strikeReach=isBakunawa?1.25f:Boss?.84f:.48f;
                if(Vector2.Distance(contact,run.Juan.Hurtbox.ClosestPoint(contact))<strikeReach)run.Juan.Hit(cast,1);
                art.Tick(dt);
                if(chargeTime<=0)
                {
                    if(actor=="v_tikbalang")
                    {
                        state=State.Attack;
                        move="charge-stop";
                        Play(move);
                    }
                    else Rest(.8f);
                }
                return;
            }
            if(state==State.Attack)
            {
                bool aiming=pattern!=null || move.StartsWith("aim_",StringComparison.Ordinal);
                if(aiming)
                {
                    Face();
                    string id=pattern!=null?Illustrations.Key(actor,"aim",dir):Full(move);
                    art.Reskin(id);
                }
                if(pattern!=null)
                {
                    float lastRelease=pattern.releases_s[pattern.releases_s.Length-1];
                    art.CastProgress=Mathf.Clamp01(age/Mathf.Max(.001f,lastRelease+pattern.recovery_s));
                    while(attackTrack.TryRelease(-cast,age,pattern.releases_s,out var occurrence))
                    {
                        art.ShowFrame(1);
                        run.Bolts.Cast(SpawnId,pattern,art.Socket(art.Clip.frames[1]),run.Juan.Center);
                        releases=occurrence+1;
                    }
                    float since=releases>0?age-pattern.releases_s[releases-1]:-1;
                    art.ShowFrame(since<0?0:since<pattern.pose_recover_after_release_s?1:releases<pattern.releases_s.Length?0:2);
                    if(releases==pattern.releases_s.Length && since>=pattern.recovery_s)Rest(.7f);
                    return;
                }
                art.Tick(dt);
                if(state!=State.Attack)return;
                if(move=="vanish" && art.Done)
                {
                    var p=Foot;p.x=run.Juan.Foot.x<run.ArenaCenter?run.Right-2.1f:run.Left+2.1f;transform.position=p;
                    move="reappear";Face();Play(move);return;
                }
                if(move=="burrow" && art.Done)
                {
                    transform.position=new Vector2(burrowExit,home.y);burrowing=false;target.enabled=true;
                    move="ambush";Face();Play(move);return;
                }
                // The supplied smoke double loops. Its summoner spends one cycle casting it.
                if(art.Done || (move=="decoy" && age>=art.Clip.length))Rest(Boss?.68f:1.12f);
                return;
            }
            rest-=dt; Face();
            if(!Boss)
            {
                float dx=run.Juan.Foot.x-Foot.x;
                var p=Foot;
                if(Mathf.Abs(dx)>3.5f)p.x+=Mathf.Sign(dx)*(flying?1.5f:1.0f)*dt;
                if(flying)p.y=Mathf.MoveTowards(p.y,home.y+Mathf.Sin(age*2.7f)*.40f,dt*2);
                else if(water)
                {
                    p.y=home.y+Mathf.Sin(age*2)*(waterRipple?.053f:.10f);
                }
                else if(!run.HasFloor(p.x,p.y))p.x=Foot.x;
                transform.position=p;
                string id=Full(walk);if(art.Clip.id!=id)Play(walk);
                else if(!IsRiver && art.Mirror!=(actor.StartsWith("v_",StringComparison.Ordinal)?!left:left))
                {art.Mirror=!art.Mirror;art.ShowFrame(art.Frame);}
            }
            else if(run.Index==3 && Mathf.Abs(run.Juan.Foot.x-Foot.x)>5.3f)
            {
                transform.position=Vector2.MoveTowards(Foot,new Vector2(run.Juan.Foot.x,Foot.y),dt*.64f);
                if(clipName!=walk)Play(walk);
            }
            art.Tick(dt);
            if(rest<=0 && Mathf.Abs(run.Juan.Foot.x-Foot.x)<(Boss?24:11.5f) &&
               (Boss || run.CanTelegraph(Center)) && run.ReserveAttack(this))Attack();
        }
        void Rest(float duration)
        {
            state=State.Roam;pattern=null;rest=duration;wardVisible=false;run.CancelWard(this);Face();Play(idle);
            if(reinforceOnRecovery)
            {
                reinforceOnRecovery=false;
                run.Reinforce();
                rest=Mathf.Max(rest,1.65f);
            }
        }
        void Attack()
        {
            string[] choices;
            if(Boss)choices=run.Index==0?Village[Phase]:run.Index==1?Forest[Phase]:run.Index==2?River[Phase]:actor=="eclipse"?Second:First;
            else choices=Basic[Array.IndexOf(Normal,actor)];
            move=choices[sequence++%choices.Length];
            if(move=="seal_break" && Mathf.Abs(run.Juan.Foot.x-Foot.x)>3.1f)move=choices[sequence++%choices.Length];
            run.Game.Audio.Creature(actor,true);
            state=State.Attack;attackTrack.Begin();cast=-attackTrack.Instance;age=0;releases=0;Face();
            pattern=Boss && run.Index==3?Array.Find(Illustrations.Book.patterns,p=>p.id==move):null;
            reinforceOnRecovery=Boss && run.Index!=1 && move!="summon" && sequence%5==0;
            if(pattern!=null){Play("aim");return;}
            Play(move);
            if(move=="burrow")
            {
                burrowExit=Mathf.Clamp(run.Juan.Foot.x+(left?-2.6f:2.6f),run.Left+1,run.Right-1);
                if(!run.HasFloor(burrowExit,home.y))burrowExit=Foot.x;
                run.Warn(burrowExit);burrowing=true;target.enabled=false;
            }
            if(move=="smoke_feint" || move=="decoy")run.Decoy(actor+"/"+(actor=="v_tikbalang"?"decoy":"smoke_feint"),Foot+new Vector2(left?-3:3,0));
            if(move=="rush" || move=="shoulder_check" || move=="bite" || move=="swallow")
                run.Warn(actor=="r_bakunawa"?run.ArenaCenter-.45f:run.Juan.Foot.x);
        }
        void OnEvent(string e,Cel f)
        {
            if(state!=State.Attack || pattern!=null)return;
            if(e=="Fully hidden"){target.enabled=false;return;}
            if(e=="Re-form at the new position"){target.enabled=true;return;}
            Vector2 origin=art.Socket(f),delta=run.Juan.Center-origin,n=delta.sqrMagnitude>.0001f?delta.normalized:Vector2.left;
            if(e=="release")
            {
                if(IsRiver){RiverRelease(origin,n);return;}
                switch(move)
                {
                    case "aim_pounce":Lunge(7,.42f,origin-Foot);return;
                    case "aim_spit":Shoot(origin,n,5,"v_fx/spit-bolt",180);return;
                    case "aim_cast":Shoot(origin,n,5.5f,"v_fx/falling-projectile",90);return;
                    case "aim_fire-throw":Shoot(origin,n,6.5f,"v_fx/burning-debris",143);return;
                    case "aim_kick":Shoot(origin,n,7,"v_fx/stone");return;
                    case "aim_ground_bolt":case "aim_air_bolt":Shoot(origin,n,Illustrations.AimSources[move].speed,"f_fx/aswang_bolt");return;
                    case "aim_kapre_smoke":Shoot(origin,n,Illustrations.AimSources[move].speed,"f_fx/smoke_shot");return;
                    case "aim_kapre_rock":case "aim_kapre_heavy":
                        var spec=Illustrations.AimSources[move];float g=spec.gravity;
                        float t=Mathf.Clamp(delta.magnitude/spec.speed,.22f,1.8f);
                        run.Bolts.Enemy(SpawnId,origin,delta/t+Vector2.up*g*t*.5f,"f_fx/boulder",.25f,-g);return;
                }
            }
            if(e=="Start travelling"){Lunge(Phase==2?12:9,.75f);return;}
            if(e.Contains("shockwave") || e=="spawn_stomp_crack"){Wave();return;}
            if(e=="warn_then_spawn_reinforcements"){run.Reinforce();return;}
            if(e=="spawn_smoke_bank" || e=="emit_smoke"){run.Decoy("f_effects/smoke_bank",run.Juan.Center+Vector2.right*1.8f);return;}
            if(e=="show_ward" || e=="warn_seal")
            {wardX=e=="show_ward"?run.Juan.Foot.x:Foot.x;wardY=run.FloorY;wardVisible=true;run.Ward(this,new Vector2(wardX,wardY),false);return;}
            if(e=="arm_ward" || e=="arm_seal"){if(wardVisible)run.Ward(this,new Vector2(wardX,wardY),true);return;}
            if(e=="trigger_ward" || e=="erupt_seal"){if(wardVisible)run.Erupt(this,new Vector2(wardX,wardY),e=="erupt_seal"?2.5f:1.4f,cast);return;}
            if(e.Contains("contact") || e.Contains("full extension") || e.Contains("reaches its target"))
            {
                if(e=="dart_contact" || e=="dive_contact" || e=="flock_dart_contact" || e=="lunge_contact" || actor=="v_tiktik")Lunge(6,.38f);
                else if(Vector2.Distance(run.Juan.Center,Center)<(Boss?3.6f:2.1f))run.Juan.Hit(cast,1);
            }
            if(e.Contains("straight down"))Shoot(Foot,Vector2.down,5,"v_fx/falling-projectile",90);
        }
        void RiverRelease(Vector2 origin,Vector2 n)
        {
            if(actor=="r_sirena")
            {
                // One compact spinning water note per cast. Match the drawn orb to its hit radius.
                var pulse=run.Bolts.Enemy(SpawnId,origin,n*5,"r_fx/volley_orb",.20f);
                pulse.art.Size=.64f;
                pulse.art.renderer.color=new Color(.75f,.86f,1);
                pulse.art.ShowFrame(0);
                return;
            }
            if(Boss && (move=="tail_sweep" || move=="body_slam" || move=="shoulder_check" || move=="rush" || move=="roar"))
                run.Splash(Mathf.Clamp(origin.x,run.Left,run.Right),1.55f);
            if(move=="summon"){run.Reinforce();return;}
            if(move=="bite" || move=="rush" || move=="shoulder_check" || move=="swoop" || move=="swallow")
            {
                Lunge(move=="swallow"?7.1f:6,.45f,origin-Foot);
                return;
            }
            if(Boss)
            {
                ReleaseBakunawaShot(origin,n);
                return;
            }
            switch(move)
            {
                case "water_spit": Shoot(origin,n,5,"r_fx/water_bolt");break;
                case "barb_spit": Shoot(origin,n,5,"r_fx/thorn_barb");break;
                default:
                    FireRiverVolley(origin,n,"r_fx/volley_orb",5,.14f);
                    break;
            }
        }

        void ReleaseBakunawaShot(Vector2 origin,Vector2 direction)
        {
            switch(move)
            {
                case "tail_sweep":
                case "body_slam":
                case "tidal_wave":
                case "flood":
                    var floodOrigin=new Vector2(Foot.x-2.7f,run.RiverSurface+.82f);
                    run.Bolts.Enemy(SpawnId,floodOrigin,Vector2.left*5.3f,"r_fx/bakunawa_surge",.65f);
                    run.Splash(floodOrigin.x,1.45f);
                    run.Shake(.09f);
                    break;
                case "eclipse":
                    run.MoonShadow();
                    goto case "crescent_barrage";
                case "crescent_barrage":
                    run.Bolts.Enemy(SpawnId,origin,direction*6,"r_fx/bakunawa_moon",.62f);
                    break;
                case "roar":
                    run.MoonShadow();
                    var blast=run.Bolts.Enemy(SpawnId,origin,direction*6,"r_fx/bakunawa_roar",.71f);
                    blast.push=Mathf.Sign(direction.x)*4;
                    break;
                default:
                    FireRiverVolley(origin,direction,"r_fx/bakunawa_volley",6,.45f);
                    break;
            }
        }

        void FireRiverVolley(Vector2 origin,Vector2 direction,string art,float speed,float radius)
        {
            int count=Illustrations.RiverShotCounts["volley_orb"];
            for(int i=0;i<count;i++)
            {
                float angle=12*(i-(count-1)*.5f);
                Vector2 arc=Quaternion.Euler(0,0,angle)*direction;
                run.Bolts.Enemy(SpawnId,origin,arc*speed,art,radius);
            }
        }
        void Shoot(Vector2 o,Vector2 n,float speed,string clip,float heading=0)=>run.Bolts.Enemy(SpawnId,o,n*speed,clip,.14f,0,heading);
        void Wave()
        {
            string clip=run.Index==0?"v_effects/shockwave":"f_effects/stomp_crack";
            for(int sign=-1;sign<=1;sign+=2)
            {
                var origin=new Vector2(Foot.x,run.FloorY+.37f);
                var direction=Vector2.right*sign*5.2f;
                run.Bolts.Enemy(SpawnId,origin,direction,clip,.20f);
            }
            run.Shake(.09f);
        }
        void Lunge(float speed,float time,Vector2? origin=null)
        {
            state=State.Charge;chargeTime=chargeDuration=time;chargeOrigin=Foot;pounce=move=="aim_pounce";
            contactOffset=origin??(Center-Foot);velocity=Vector2.right*(left?-speed:speed);
            if(flying)velocity=(run.Juan.Center-Foot).normalized*speed;
            if(actor=="v_tikbalang")Play(Phase==2?"fury-charge":"stampede");
        }
        void ApplyBurnInk()
        {
            if(!burn.Active)
            {
                art.renderer.sharedMaterial=Illustrations.Ink;
                if(burnProperties!=null)art.renderer.SetPropertyBlock(null);
                return;
            }
            if(burnProperties==null)burnProperties=new MaterialPropertyBlock();
            art.renderer.sharedMaterial=Illustrations.BurningInk;
            art.renderer.GetPropertyBlock(burnProperties);
            burnProperties.SetFloat(burnStrength,burn.InkStrength(run.Game.Prefs.reducedMotion));
            art.renderer.SetPropertyBlock(burnProperties);
        }
        public void Damage(int amount,bool burning,bool tick=false)
        {
            if(!Hittable || amount<=0)return;
            if(!tick)run.Sound("enemy hit");
            int previousPhase=Phase;
            if(lives!=null){lives.Hit(amount);HP=lives.Health;}
            else HP=Math.Max(0,HP-amount);
            if(burning){burn.Refresh(run.Balance.burnTime,run.Balance.burnInterval);ApplyBurnInk();}
            if(HP==0)
            {
                if(!Boss)run.Game.Audio.Creature(actor,false,true);
                if(!run.Game.Prefs.reducedMotion)run.FinishBurst(Center,Boss);
                if(actor=="v_tiktik" && run.Index==0)run.QueueDialogue("bayan-shot");
                reinforceOnRecovery=false;
                if(Boss)run.BossLifeEnded();
                target.enabled=false;pattern=null;burn.Clear();ApplyBurnInk();deathY=Foot.y+(art.AtlasActive?0:FlightRegistration);
                if(flying)transform.position=new Vector2(Foot.x,deathY);
                run.Bolts.Clear(SpawnId);run.CancelWard(this);run.ClearOwned(this);
                state=actor=="mangkukulam"?State.FirstCollapse:State.Death;Play(death);
                if(water)run.Splash(Foot.x,Boss?2.1f:.95f);
                if(flying)settledY=run.LandingSurface(Foot)+(art.AtlasActive?0:art.Clip.settledPivotHeight*transform.localScale.y);
                return;
            }
            if(Boss && lives==null && Phase!=previousPhase)
            {
                reinforceOnRecovery=false;
                run.ClearOwned(this);run.CancelWard(this);sequence=0;armor=1.2f;
                if(actor=="f_kapre" && Phase==2){idle="ember_idle";state=State.Attack;pattern=null;move="enrage";Play(move);}
                else Rest(.85f);
                return;
            }
            if(!tick && armor<=0)
            {
                reinforceOnRecovery=false;
                // Boss poise gives a full attack opportunity between valid interruptions.
                armor=Boss?3.5f:.45f;state=State.Hurt;pattern=null;run.CancelWard(this);run.ClearOwned(this);Play(hurt);
            }
        }
        void LifeTick(float dt)
        {
            art.Tick(dt);
            if(flying && state==State.Death)
            {
                var f=art.Clip.frames[art.Frame];float k=f.fall>=0?f.fall:(float)art.Frame/(art.Clip.frames.Length-1);
                if(art.AtlasActive && (actor=="v_tiktik" || actor=="v_manananggal"))
                {
                    // Atlas death cels start at the flight pivot and settle at the ground.
                    float progress=Mathf.Clamp01(art.Progress/.68f);
                    k=progress*progress;
                }
                transform.position=new Vector2(Foot.x,Mathf.Lerp(deathY,settledY,k));
            }
            if(state==State.Fade && shadow.enabled)
            {
                var tint=shadow.color;
                tint.a=.45f*(1f-(float)art.Frame/Math.Max(1,art.Clip.frames.Length-1));
                shadow.color=tint;
            }
            if(!art.Done)return;
            switch(state)
            {
                case State.FirstCollapse:
                    if(lives.Complete(BossLife.Collapse)){state=State.Revive;actor="eclipse";run.IntroduceBoss(4);Play("revive");}
                    break;
                case State.Revive:
                    if(lives.Complete(BossLife.Revival)){maximum=HP=lives.Health;walk="walk";target.enabled=true;sequence=0;armor=1.2f;Rest(.95f);}
                    break;
                case State.Death:
                    if(lives!=null && !lives.Complete(BossLife.FinalDeath))break;
                    if(fade!=""){state=State.Fade;Play(fade);}else Finish();
                    break;
                case State.Fade:if(lives==null || lives.Complete(BossLife.Disappearance))Finish();break;
            }
        }
        void Finish(){if(Finished)return;state=State.Gone;gameObject.SetActive(false);if(Boss)run.BossFinished();}
    }
}
