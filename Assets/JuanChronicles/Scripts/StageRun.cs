using System;
using System.Collections.Generic;
using UnityEngine;

namespace AntingAnting
{
    [Serializable] public class EnemySpawn {public string actor;public float x,y,at,scale;}
    [Serializable] public class GroundThreat {public string kind;public float x,width,top;}
    [Serializable] public class StageInfo
    {
        public string id;public float length,bossX,bossY,bossGate,checkpoint;public int bossHealth;
        public EnemySpawn[] spawns;public GroundThreat[] hazards;
    }
    public sealed class StageRun
    {
        public const int WorldLayer=8,PlayerLayer=9,EnemyLayer=10,HazardLayer=12;
        const int RouteEnemyLimit=4;
        public ChronicleGame Game {get;} public ChronicleInput Input=>Game.Input; public Balance Balance=>Game.Balance;
        public StageInfo Config {get;} public Transform Root {get;} public JuanActor Juan {get;}
        public Projectiles Bolts {get;} public PhysicsMaterial2D Grip {get;}
        public int Index {get;} public float FloorY=>0;
        public float Left=>Index==2?1:inArena?Config.bossGate-.35f:0;
        public float Right=>Index==2?18:Config.length;
        public float ArenaCenter=>(Left+Right)*.5f;
        public float PlayerRight=>river!=null && inArena?ArenaCenter:Right;
        public bool Paused=>Game.Modal;
        readonly Camera camera;readonly EnemyActor template;
        readonly List<EnemyActor> enemies=new List<EnemyActor>();
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        public IReadOnlyList<EnemyActor> EnemiesUnderTest => enemies;
        public EnemyActor SpawnOrdinaryForTest(string kind,Vector2 position)=>Spawn(kind,position,false);
        public IEnumerable<(string kind,float progress,float offset)> RouteArrivalsUnderTest
        {
            get
            {
                foreach(var arrival in routeArrivals)
                    yield return (arrival.actor,arrival.at,arrival.offset);
            }
        }
#endif
        readonly List<StageEffect> effects=new List<StageEffect>();
        readonly List<Warning> warnings=new List<Warning>();
        readonly Stack<StageEffect> effectPool=new Stack<StageEffect>();
        readonly Stack<Warning> warningPool=new Stack<Warning>();
        readonly Queue<string> dialogue=new Queue<string>();
        bool roadSpoken,bossIntroduced,bossChallenged;
        readonly Dictionary<EnemyActor,StageEffect> wards=new Dictionary<EnemyActor,StageEffect>();
        readonly System.Random combat;
        readonly RouteArrival[] routeArrivals;
        static readonly string[][] Reinforcements={
            new[]{"v_tiktik","v_tiyanak","v_manananggal"},new[]{"f_aswang","f_forest_tiktik","f_duwende"},
            new[]{"r_shokoy","r_flying_aswang","r_sirena"},new[]{"v_tiyanak","f_aswang","f_forest_tiktik"}};
        CameraFollow follow; Bounds deckBounds;
        EnemyActor boss;bool inArena,won,lost,resultReady,deathCleanup,clearBossSupport;
        float elapsed,progress,shake,riverGoal,hudClock,moonTime;
        float nextRiverThreat;
        readonly StagePanorama background;
        readonly RiverPresentation river;
        int waveIndex,nextEnemy;string savedCheckpoint;long hazardSerial=long.MinValue/2;
        readonly List<Hazard> hazards=new List<Hazard>();
        sealed class Hazard {public GroundThreat data;public float nextHit;}
        sealed class StageEffect {public GameObject go;public ReelPlayer art;public float life;public bool hold;public Action<string,Cel> marker;}
        sealed class Warning {public Vector2 p;public float time,scale;public string action;public EnemyActor owner;public SpriteRenderer mark;}
        readonly struct RouteArrival
        {
            public readonly string actor;
            public readonly float at,offset,height,scale;
            public RouteArrival(string actor,float at,float offset,float height,float scale)
            {
                this.actor=actor;this.at=at;this.offset=offset;this.height=height;this.scale=scale;
            }
        }
        public StageRun(ChronicleGame game,ChronicleScene scene,bool retrying=false)
        {
            Game=game;camera=scene.view;Root=scene.transform;
            Config=JsonUtility.FromJson<StageInfo>(scene.stageData.text);Index=Campaign.Index(Config.id);
            template=scene.enemyPrefab;Grip=scene.surface;
            combat=new System.Random(unchecked(game.Save.seed+Index*9239+31));
            routeArrivals=BuildRouteArrivals(new System.Random(unchecked(game.Save.seed*397+Index*4637+17)));
            background=scene.panorama;
            background.Prepare();
            Input.BindAimCamera(camera);
            if(Index==2)
            {
                deckBounds = scene.deck.bounds;
                river = new RiverPresentation(Root, scene.canoe, scene.deck, RiverSurface);
            }
            else
            {
                StageTerrain.DressRoute(scene.ground, scene.groundTile);
                BuildHazards();
            }
            Bolts=new Projectiles(this);
            savedCheckpoint=game.Save.checkpoint;
            bool atBoss=savedCheckpoint=="boss";
            progress=atBoss?Config.bossGate:savedCheckpoint=="route"?Config.checkpoint:0;
            if(Index==2)riverGoal=Config.bossGate;
            float spawnX=Index==2?deckBounds.center.x:atBoss?Config.bossGate+1.25f:savedCheckpoint=="route"?Config.checkpoint:2.1f;
            Juan=UnityEngine.Object.Instantiate(scene.playerPrefab,Root);Juan.Prepare(this,new Vector2(spawnX,.08f),retrying);
            while(waveIndex<routeArrivals.Length && routeArrivals[waveIndex].at<progress-3)waveIndex++;
            UpdateRiver();
            follow=new CameraFollow(camera);DrawHud();FrameCamera(1,true);
        }
        RouteArrival[] BuildRouteArrivals(System.Random random)
        {
            var roster=(EnemySpawn[])Config.spawns.Clone();
            // Each authored enemy still appears once in the shuffled lineup.
            for(int i=roster.Length-1;i>0;i--)
            {
                int j=random.Next(i+1);
                (roster[i],roster[j])=(roster[j],roster[i]);
            }
            var arrivals=new RouteArrival[roster.Length*2];
            for(int i=0;i<roster.Length;i++)
            {
                float first=Config.spawns[i].at+Mathf.Lerp(-1.8f,1.8f,(float)random.NextDouble());
                float second=Mathf.Min(Config.bossGate-3,first+Mathf.Lerp(3.5f,6f,(float)random.NextDouble()));
                arrivals[i*2]=Arrival(roster[i],first);
                arrivals[i*2+1]=Arrival(roster[random.Next(roster.Length)],second);
            }
            Array.Sort(arrivals,(a,b)=>a.at.CompareTo(b.at));
            return arrivals;

            RouteArrival Arrival(EnemySpawn source,float at)
            {
                float lead=Index==2?Mathf.Abs(source.x-ArenaCenter):Mathf.Abs(source.x-source.at);
                float offset=Mathf.Clamp(lead+Mathf.Lerp(-2.6f,1.6f,(float)random.NextDouble()),4.5f,9f);
                if(random.Next(2)==0)offset=-offset;
                float height=EnemyActor.IsFlyer(source.actor)
                    ? Mathf.Clamp(source.y+Mathf.Lerp(-.8f,.6f,(float)random.NextDouble()),2.45f,4.4f)
                    : 0;
                return new RouteArrival(source.actor,at,offset,height,source.scale>0?source.scale:1);
            }
        }
        void QueueRouteArrivals()
        {
            if(waveIndex>=routeArrivals.Length || progress<routeArrivals[waveIndex].at)return;
            int slots=RouteEnemyLimit-ActiveOrdinary();
            foreach(var warning in warnings)
                if(warning.action!="warn")slots--;
            while(waveIndex<routeArrivals.Length && progress>=routeArrivals[waveIndex].at)
            {
                var arrival=routeArrivals[waveIndex];
                if(progress>arrival.at+16){waveIndex++;continue;}
                if(slots<=0)return;
                float x=Juan.Foot.x;
                if(!QueueSpawn(new Vector2(x+arrival.offset,arrival.height),arrival.actor,.84f,null,arrival.scale) &&
                   !QueueSpawn(new Vector2(x-arrival.offset,arrival.height),arrival.actor,.84f,null,arrival.scale))return;
                waveIndex++;
                slots--;
            }
        }
        void BuildHazards()
        {
            foreach(var info in Config.hazards)
            {
                Visual("f_effects/burrow_mound",new Vector2(info.x,.08f),float.PositiveInfinity);
                hazards.Add(new Hazard{data=info});
            }
        }
        void ResolveHazard(Hazard hazard)
        {
            var h=hazard.data;
            if(elapsed<hazard.nextHit || Mathf.Abs(Juan.Foot.x-h.x)>=h.width*.5f+.22f ||
                Juan.Foot.y>=h.top || Juan.Foot.y<-.2f)return;
            hazard.nextHit=elapsed+1;
            Juan.Hit(--hazardSerial,1);
        }
        public bool HasFloor(float x,float y)=>Physics2D.Raycast(new Vector2(x,y+.25f),Vector2.down,.8f,1<<WorldLayer).collider;
        // Water meets the hull 15.4959 reference pixels below the standing rim.
        public float RiverSurface => -15.4959f * CameraFraming.ReferenceStageHeight / 540f;
        public void Splash(float x, float size)
        {
            if (river == null) return;
            river.Splash(x, size);
            Sound("splash");
        }
        public bool CanTelegraph(Vector2 point)
        {
            var viewport=camera.WorldToViewportPoint(point);
            return viewport.x>.035f && viewport.x<.965f && viewport.y>.08f && viewport.y<.93f &&
                !Game.UI.IsUnderTouchPad(camera.WorldToScreenPoint(point));
        }
        public bool ReserveAttack(EnemyActor attacker)
        {
            if(river==null)return true;
            if(!attacker.Boss && elapsed<nextRiverThreat)return false;
            foreach(var enemy in enemies)
                if(enemy!=attacker && enemy.Attacking)return false;
            nextRiverThreat=elapsed+(attacker.Boss?1.55f:1.30f);
            return true;
        }
        public float BancaCenter => river.DeckPosition.x;
        public float BancaVerticalSpeed => river?.VerticalSpeed ?? 0;
        float BesideHull(float x)
        {
            const float clearance=.35f;
            float gap=deckBounds.extents.x+clearance;
            float center=BancaCenter;
            if(Mathf.Abs(x-center)>=gap || Mathf.Abs(river.DeckPosition.y)>.85f)
                return x;
            float left=center-gap,right=center+gap;
            if(left<Left+.85f)return right;
            if(right>Right-.85f)return left;
            return x<center?left:right;
        }

        Rect RiverBounds()
        {
            // Keep the whole hull inside the playable shoreline and the viewport.
            float halfWidth=camera.orthographicSize*camera.aspect;
            float margin=deckBounds.extents.x+.25f;
            float left=Mathf.Max(Left,ArenaCenter-halfWidth)+margin;
            float right=Mathf.Min(PlayerRight,ArenaCenter+halfWidth)-margin;
            return Rect.MinMaxRect(left,RiverPresentation.NearBank,right,RiverPresentation.FarBank);
        }

        public float BakunawaChargeX(float x) => Mathf.Clamp(x,Config.bossX-.62f,Config.bossX+.28f);
        public float LandingSurface(Vector2 origin)
        {
            if(Index==2)return RiverSurface;
            var hit=Physics2D.Raycast(origin+Vector2.up*.1f,Vector2.down,16,1<<WorldLayer);
            return hit.collider?hit.point.y:FloorY;
        }
        public void MoonShadow(){moonTime=2.1f;}
        void UpdateRiver()
        {
            if(Index!=2)return;
            background.transform.localPosition=Vector2.left*progress;
        }
        public void Step(float dt)
        {
            float fixedStep=dt;
            while(dt>.000001f && !Paused && !Game.Busy && !won && !lost)
            {
                float slice=Mathf.Min(dt,1f/60);StepOnce(slice);dt-=slice;
            }
            if(river==null || Paused || Game.Busy || Juan.Dead || won || lost)return;
            float drift=river.Steer(Input.Move,fixedStep,Game.Prefs.reducedMotion,RiverBounds());
            var deck=river.DeckPosition;
            if(Juan.Foot.y>=deck.y-.25f && Mathf.Abs(Juan.Foot.x-deck.x)<1.28f)
            {
                var velocity=Juan.Body.linearVelocity;
                velocity.x+=drift;
                // Match the deck while standing. Airborne riders keep their jump velocity.
                if(Juan.Grounded)velocity.y=river.VerticalSpeed;
                Juan.Body.linearVelocity=velocity;
            }
        }
        void StepOnce(float dt)
        {
            elapsed+=dt;
            if(moonTime>0)
            {
                moonTime=Mathf.Max(0,moonTime-dt);
                float shade=Mathf.Min(1,Mathf.Min((2.1f-moonTime)*2,moonTime*2));
                var color=Color.Lerp(Color.white,new Color(.52f,.55f,.79f),shade);
                background.Tint(color);
            }
            background.Tick(dt,Game.Prefs.reducedMotion);
            if(Juan.Dead)
            {
                if(deathCleanup)
                {
                    deathCleanup=false;Bolts.Clear();ClearWaves();
                    foreach(var fx in effects)fx.go.SetActive(false);
                }
                Juan.Tick(dt);Game.UI.Cooldowns(Juan);return;
            }
            progress=Index==2?Mathf.Min(riverGoal,progress+dt*2.8f):Mathf.Max(progress,Juan.Foot.x);
            UpdateRiver();
            Juan.Tick(dt);Game.UI.Cooldowns(Juan);if(Juan.Dead)return;
            if(!inArena)
            {
                if(progress>=Config.checkpoint && savedCheckpoint=="start" && !Checkpoint("route"))return;
                if(progress>=Config.bossGate){BeginBoss();if(Game.Busy || Paused)return;}
                else QueueRouteArrivals();
            }
            for(int i=warnings.Count-1;i>=0;i--)
            {
                var w=warnings[i];w.time-=dt;if(w.time>0)continue;
                warnings.RemoveAt(i);
                w.mark.gameObject.SetActive(false);
                if(w.action!="warn" && ActiveOrdinary()<(inArena?2:RouteEnemyLimit))
                {
                    if(SpawnIsClear(w.p,w.action,w.scale))Spawn(w.action,w.p,false,w.scale);
                    else QueueSpawn(w.p,w.action,.72f,w.owner,w.scale);
                }
                RecycleWarning(w);
            }
            for(int i=enemies.Count-1;i>=0;i--)
            {
                var e=enemies[i];e.Tick(dt);
                if(Juan.Dead)return;
                if(e.Finished){enemies.RemoveAt(i);UnityEngine.Object.Destroy(e.gameObject);}
                else if(!e.Boss && Mathf.Abs(e.Foot.x-Juan.Foot.x)>22)
                {
                    Bolts.Clear(e.SpawnId);CancelWard(e);ClearOwned(e);
                    enemies.RemoveAt(i);UnityEngine.Object.Destroy(e.gameObject);
                }
            }
            Physics2D.SyncTransforms();
            Bolts.Tick(dt);
            if(Juan.Dead)return;
            for(int i=effects.Count-1;i>=0;i--)
            {
                var e=effects[i];if(!e.hold)e.art.Tick(dt);e.life-=dt;
                if(e.life<=0 || (e.art.Done && !float.IsPositiveInfinity(e.life)))
                {RecycleEffect(e);effects.RemoveAt(i);}
            }
            if((hudClock-=dt)<=0){hudClock=.10f;Hud();}
        }
        // Resolve hazards and encounter completion after the physics step.
        public void ResolveContacts()
        {
            if(won || lost || Juan.Dead || Paused || Game.Busy)return;
            if(river!=null && inArena && Juan.Foot.x>PlayerRight-.32f)
            {
                Juan.Body.position=new Vector2(PlayerRight-.32f,Juan.Foot.y);
                var velocity=Juan.Body.linearVelocity;
                velocity.x=Mathf.Min(0,velocity.x);
                Juan.Body.linearVelocity=velocity;
            }
            if(Juan.Foot.y< -2.15f){Juan.Hit(long.MinValue,99,true);return;}
            foreach(var h in hazards)ResolveHazard(h);
            if(Juan.Dead)return;
            UpdateHeart();
            if(clearBossSupport)
            {
                clearBossSupport=false;
                for(int i=enemies.Count-1;i>=0;i--)
                {
                    var support=enemies[i];
                    if(support.Boss)continue;
                    support.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(support.gameObject);
                    enemies.RemoveAt(i);
                }
                foreach(var w in warnings)RecycleWarning(w);
                warnings.Clear();
                Bolts.ClearHostile();
            }
            if(!Juan.Dead && resultReady){won=true;Game.Win(Config.id);return;}
            if(!roadSpoken && Juan.Grounded)
            {
                roadSpoken=true;
                if(savedCheckpoint=="start" && Index<3)QueueDialogue(Config.id+"-road");
            }
            if(boss && boss.Targetable && boss.HP>0)
            {
                if(!bossIntroduced && Index<3)
                {
                    bossIntroduced=true;
                    QueueDialogue(Config.id+"-intro");
                }
                if(!bossChallenged && (Index<3?boss.HP<=Config.bossHealth*2/3:
                    boss.Kind=="eclipse" && boss.HP<=Illustrations.Book.eclipseHP/2))
                {
                    bossChallenged=true;
                    QueueDialogue(Config.id+"-challenge");
                }
            }
            if(dialogue.Count>0 && Juan.Grounded && (!boss || boss.ConversationWindow))Game.Speak(dialogue.Dequeue());
        }
        public void QueueDialogue(string id)
        {
            if(!Game.Save.clears.Contains(Config.id) && !Game.Save.heard.Contains(id) && !dialogue.Contains(id))
                dialogue.Enqueue(id);
        }
        bool Checkpoint(string id)
        {
            savedCheckpoint=Game.Save.checkpoint=id;
            if(id!="boss")Game.UI.Tell("Checkpoint reached",1.5f);
            return Game.Persist();
        }
        public void IntroduceBoss(int index)
        {
            Game.Audio.Boss(index);
            Game.UI.BossEntrance(index);
            Shake(.07f);
        }

        public void FinishBurst(Vector2 point,bool major)
        {
            Visual("juan/blast_hit",point,.19f,major?1.45f:.77f);
            if(major)Shake(.12f);
        }

        void BeginBoss()
        {
            if(savedCheckpoint!="boss" && !Checkpoint("boss"))return;
            inArena=true;
            if(river!=null)
            {
                float shift=river.MoveInsideEncounter(RiverBounds());
                Juan.Body.position+=Vector2.right*shift;
            }
            ClearWaves();Bolts.Clear();
            if(Index==3 && !Game.Save.stories.Contains("reveal")){Game.StartStory("reveal");return;}
            var name=new[]{"v_tikbalang","f_kapre","r_bakunawa","mangkukulam"}[Index];
            IntroduceBoss(Index);
            boss=Spawn(name,new Vector2(Config.bossX,Index==2?RiverSurface:Config.bossY),true);
        }
        EnemyActor Spawn(string kind,Vector2 p,bool isBoss,float scale=1)
        {
            if(Index==2 && EnemyActor.IsSwimmer(kind))
                p=new Vector2(BesideHull(p.x),RiverSurface);
            var e=UnityEngine.Object.Instantiate(template,Root);e.Prepare(this,kind,p,isBoss,++nextEnemy,scale);enemies.Add(e);return e;
        }
        int ActiveOrdinary(){int n=0;foreach(var e in enemies)if(!e.Boss && e.OccupiesEncounterSlot)n++;return n;}
        public void Reinforce()
        {
            if(clearBossSupport || !boss || ActiveOrdinary()>0 || warnings.Count>0)return;
            var family=Reinforcements[Index];
            int first=combat.Next(family.Length);
            string kind=family[first];
            bool fromRight=combat.Next(2)==0;
            float inset=Mathf.Lerp(1.6f,3.1f,(float)combat.NextDouble());
            float x=fromRight?Right-inset:Left+inset;
            float y=EnemyActor.IsFlyer(kind)?2.8f:0;
            if(Mathf.Abs(x-Juan.Foot.x)<4.5f || !QueueSpawn(new Vector2(x,y),kind,1.1f,boss,1))
            {
                fromRight=!fromRight;
                x=fromRight?Right-inset:Left+inset;
                if(!QueueSpawn(new Vector2(x,y),kind,1.1f,boss,1))return;
            }
            bool late=Index==3?boss.Kind=="eclipse":boss.HP<=Config.bossHealth/3;
            float secondX=x+(fromRight?-3.2f:3.2f);
            if(late && Mathf.Abs(secondX-Juan.Foot.x)>4 && combat.Next(3)==0)
            {
                kind=family[(first+1+combat.Next(family.Length-1))%family.Length];
                QueueSpawn(new Vector2(secondX,EnemyActor.IsFlyer(kind)?3.2f:0),kind,1.55f,boss,1);
            }
        }
        bool SpawnIsClear(Vector2 p,string kind,float scale)
        {
            EnemyActor.OrdinaryHurtbox(kind,out var size,out var offset);
            scale*=EnemyActor.ReadabilityScale(kind);
            var center=p+offset*scale;
            if(Index==2 && Game.UI.IsUnderTouchPad(camera.WorldToScreenPoint(center)))return false;
            if(Mathf.Abs(center.x-Juan.Center.x)<2.2f && Mathf.Abs(center.y-Juan.Center.y)<2.1f)return false;
            if(Index!=2 && !EnemyActor.IsFlyer(kind) && !HasFloor(p.x,p.y))return false;
            // Exclude the standing contact at the road, while checking the space occupied by the actor.
            return !Physics2D.OverlapBox(center+Vector2.up*.035f,size*scale-Vector2.one*.05f,0,(1<<WorldLayer)|(1<<EnemyLayer));
        }
        bool QueueSpawn(Vector2 p,string kind,float delay,EnemyActor owner,float scale)
        {
            if(Index==2 && EnemyActor.IsSwimmer(kind))
                p=new Vector2(BesideHull(p.x),RiverSurface);
            float start=p.x;
            for(int i=0;i<9;i++)
            {
                float offset=((i+1)/2)*(i%2==0?-1:1)*1.5f;
                p.x=Mathf.Clamp(start+offset,Left+.85f,Right-.85f);
                if(Index==2 && EnemyActor.IsSwimmer(kind))p.x=BesideHull(p.x);
                if(!SpawnIsClear(p,kind,scale) || warnings.Exists(w=>w.action!="warn" && (w.p-p).sqrMagnitude<4))continue;
                Queue(p,kind,delay,owner,scale);return true;
            }
            return false;
        }
        void Queue(Vector2 p,string type,float delay,EnemyActor owner,float scale=1)
        {
            // The marker lives inside the camera bounds even when the arriving actor is just outside.
            var item=warningPool.Count>0?warningPool.Pop():new Warning {mark=Illustrations.Renderer(Root,"Incoming",7)};
            var r=item.mark;
            r.name="Incoming "+type;
            r.gameObject.SetActive(true);
            r.sprite=Illustrations.SpriteFor(Illustrations.Clip("m_fx/ward").frames[0]);
            r.transform.position=p;
            r.transform.localScale=Vector3.one*(1.2f/r.sprite.bounds.size.x);
            item.p=p;item.action=type;item.time=delay;item.owner=owner;item.scale=scale;
            warnings.Add(item);
        }
        void RecycleWarning(Warning item)
        {
            item.owner=null;
            item.mark.gameObject.SetActive(false);
            if(warningPool.Count<16)warningPool.Push(item);else UnityEngine.Object.Destroy(item.mark.gameObject);
        }
        public void Warn(float x)=>Queue(new Vector2(x,.16f),"warn",.55f,null);
        StageEffect Visual(string clip,Vector2 pos,float life,float size=1f)
        {
            StageEffect e;
            if(effectPool.Count>0)e=effectPool.Pop();
            else
            {
                var go=new GameObject(clip);
                go.transform.SetParent(Root,false);
                e=new StageEffect { go=go,art=new ReelPlayer(go.transform,16) };
            }
            e.go.name=clip;
            e.go.transform.position=pos;
            e.go.transform.localScale=Vector3.one;
            e.go.SetActive(true);
            e.art.Size=size;
            e.art.renderer.color=Color.white;
            e.art.Play(clip);
            e.life=life;
            effects.Add(e);
            return e;
        }
        void RecycleEffect(StageEffect e)
        {
            if(e.marker!=null)e.art.Marker-=e.marker;
            e.marker=null;e.hold=false;
            e.go.SetActive(false);
            if(effectPool.Count<24)effectPool.Push(e);else UnityEngine.Object.Destroy(e.go);
        }
        public void Effect(string clip,Vector2 pos)=>Visual(clip,pos,Illustrations.Clip(clip).length);
        public void FlashShot(Vector2 fingertip)=>Visual("juan/blast_hit",fingertip,.08f,.40f);
        public void Decoy(string clip,Vector2 pos){var e=Visual(clip,pos,1.4f);e.art.renderer.color=new Color(.75f,.65f,.88f,.65f);}
        static Sprite heartIcon;
        SpriteRenderer heart;
        Vector2 heartAnchor;
        bool heartUsed;
        static Sprite HeartIcon()
        {
            if(heartIcon)return heartIcon;
            // Small outlined pixel heart with a cream highlight.
            string[] pixels={
                "  ###   ###  "," #+++###+++# ","#+**+++++++-#",
                "#+*++++++++-#","#+++++++++--#","#+++++++++--#",
                " #+++++++--# ","  #+++++--#  ","   #+++--#   ",
                "    #+--#    ","     #-#     ","      #      "};
            var tex=new Texture2D(13,12,TextureFormat.RGBA32,false);
            tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<12;y++)for(int x=0;x<13;x++)
            {
                char c=pixels[y][x];
                tex.SetPixel(x,11-y,c=='#'?new Color32(63,24,52,255):
                    c=='+'?new Color32(255,55,81,255):c=='-'?new Color32(185,27,66,255):
                    c=='*'?new Color32(255,244,196,255):new Color32(0,0,0,0));
            }
            tex.Apply(false,true);
            heartIcon=Sprite.Create(tex,new Rect(0,0,13,12),Vector2.one*.5f,18,0,SpriteMeshType.FullRect);
            return heartIcon;
        }
        Vector2 FindHeartSpot()
        {
            // Test nearby ledges in both directions before placing a jump pickup.
            var foot=Juan.Foot;
            for(int i=0;i<6;i++)
            {
                float x=foot.x+(i%2==0?1:-1)*(2.4f-.55f*(i/2));
                if(x<Left+.45f || x>PlayerRight-.45f)continue;
                var hit=Physics2D.Raycast(new Vector2(x,foot.y+1.35f),Vector2.down,2.5f,1<<WorldLayer);
                if(!hit.collider || hit.normal.y<.7f)continue;
                bool safe=true;
                foreach(var h in hazards)
                    if(Mathf.Abs(x-h.data.x)<h.data.width*.5f+.65f)safe=false;
                if(safe)return hit.point+Vector2.up*.85f;
            }
            return foot+Vector2.up*2.45f;
        }
        void UpdateHeart()
        {
            if(heartUsed || Juan.Dead || Juan.HP>=Balance.health)return;
            if(!heart)
            {
                if(Juan.HP>Mathf.Max(1,Balance.health/2) || !Juan.Grounded)return;
                heart=Illustrations.Renderer(Root,"Recovery heart",25);
                heart.sprite=HeartIcon();
                if(river==null)heartAnchor=FindHeartSpot();
                else heartAnchor=new Vector2(Juan.Foot.x>BancaCenter?-.72f:.72f,.85f);
            }
            if(river==null && heartAnchor.x<Left && Juan.Grounded)heartAnchor=FindHeartSpot();
            Vector2 point=heartAnchor;
            if(river!=null)point+=(Vector2)river.DeckPosition;
            if(!Game.Prefs.reducedMotion)point.y+=.065f*Mathf.Sin(elapsed*4);
            heart.transform.position=point;
            // Only capsule contact can consume the pickup. No timer or attraction.
            if((Juan.Hurtbox.ClosestPoint(point)-point).sqrMagnitude>.28f*.28f)return;
            if(!Juan.HealOne())return;
            heartUsed=true;
            UnityEngine.Object.Destroy(heart.gameObject);
            Game.UI.Tell("+1 HP",1.3f);
            Hud();
        }
        public void Explosion(Vector2 pos)
        {
            var e=Visual("juan/big_explosion",pos,Illustrations.Clip("juan/big_explosion").length);
            e.marker=(marker,f)=>
            {
                if(marker!="area_damage_once")return;
                foreach(var enemy in enemies)
                    if(enemy.Hittable && Vector2.Distance(enemy.Center,pos)<=Balance.blastRadius)enemy.Damage(Balance.blastDamage,false);
            };
            e.art.Marker+=e.marker;
        }
        public void Ward(EnemyActor owner,Vector2 p,bool armed)
        {
            if(!wards.TryGetValue(owner,out var w)){w=Visual("m_fx/ward",p+Vector2.up*.12f,float.PositiveInfinity);w.hold=true;wards.Add(owner,w);}
            w.art.ShowFrame(armed?1:0);w.art.renderer.color=armed?Color.white:new Color(1,.8f,1,.8f);
        }
        public void Erupt(EnemyActor owner,Vector2 p,float r,long id)
        {if(Mathf.Abs(Juan.Foot.x-p.x)<r && Juan.Foot.y<1.15f)Juan.Hit(id,1);Effect("m_fx/eclipse_impact",p+Vector2.up*.35f);CancelWard(owner);}
        public void CancelWard(EnemyActor owner)
        {if(wards.TryGetValue(owner,out var w)){wards.Remove(owner);w.life=0;w.go.SetActive(false);}}
        public void ClearOwned(EnemyActor owner)
        {
            for(int i=warnings.Count-1;i>=0;i--)if(warnings[i].owner==owner){RecycleWarning(warnings[i]);warnings.RemoveAt(i);}
        }
        void ClearWaves()
        {
            foreach(var e in enemies)
                if(e)
                {
                    e.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(e.gameObject);
                }
            enemies.Clear();
            foreach(var w in warnings)RecycleWarning(w);warnings.Clear();
        }
        public void PlayerFell(){deathCleanup=true;}
        // Retire this encounter's summons after all impacts in the lethal step have been considered.
        public void BossLifeEnded(){clearBossSupport=true;}
        public void BossFinished(){resultReady=true;}
        public void Defeat(){if(lost)return;lost=true;Game.Audio.PlayOutcome(false);Game.Fail();}
        public void Sound(string name)=>Game.Audio.Play(name);
        public void Shake(float strength){if(!Game.Prefs.reducedMotion && !Game.Prefs.disableCameraShake)shake=strength;}
        // A rotation or multi-window resize can also happen behind a dialog.
        float framedAspect;
        public void RefreshBackdrop()
        {
            if (!Mathf.Approximately(camera.aspect,framedAspect)) FrameCamera(0,true);
        }

        public void FrameCamera(float dt,bool snap=false)
        {
            float x=Index==2 || inArena?ArenaCenter:Juan.Foot.x+follow.LookAhead(Juan.Body.linearVelocity.x,dt);
            float requiredWidth=Index==2?(inArena?18.7f:15.4f):inArena?Right-Left:12.2f;
            float size=Mathf.Max(CameraFraming.ReferenceStageHeight * .5f, requiredWidth / (2 * camera.aspect));
            float centerY=FloorY+size*(2f*(Index==2?419f:516f)/540f-1f);
            float half=size*camera.aspect;
            if(Index!=2)
            {
                float margin=Mathf.Min(half,Config.length*.5f);
                x=Mathf.Clamp(x,margin,Config.length-margin);
            }
            shake=Game.Prefs.reducedMotion || Game.Prefs.disableCameraShake ? 0 : Mathf.MoveTowards(shake,0,dt*.7f);
            follow.Move(new Vector2(x,centerY),size,dt,snap,shake,elapsed);
            size=camera.orthographicSize;
            half=size*camera.aspect;
            var eye=camera.transform.position;
            if(Index!=2)eye.x=Mathf.Clamp(eye.x,half,Config.length-half);
            camera.transform.position=eye;
            if (!Game.Modal) Game.UI.KeepPlayerVisible(camera.WorldToScreenPoint(Juan.Center));
            float travel=Index==2?progress/Config.bossGate:Mathf.InverseLerp(half,Config.length-half,eye.x);
            framedAspect=camera.aspect;
            background.Frame(camera,travel);
            river?.Frame(Game.Prefs.reducedMotion);
            if(river!=null)Juan.RideSwell(river.RiderOffset(Juan.transform.position), river.RockAngle);
            foreach(var w in warnings)
            {
                float cx=camera.transform.position.x;
                float y=Mathf.Clamp(w.p.y+.35f,camera.transform.position.y-size+.55f,camera.transform.position.y+size-.55f);
                w.mark.transform.position=new Vector2(Mathf.Clamp(w.p.x,cx-half+.55f,cx+half-.55f),y);
                w.mark.color=new Color(1,.78f,.40f,.83f);
            }
        }
        public void DrawHud()
        {
            Game.UI.Controls(true, Game.Save.equipped);
            Game.UI.Cooldowns(Juan);
            Hud();
        }
        void Hud()
        {
            string special=Game.Save.equipped;
            string guide="";
            if(Index==0 && !inArena && !Game.Save.clears.Contains("bayan"))
            {
                if(progress<13)guide="Move with the left stick. Aim with the right.";
                else if(progress<22)guide="Hold and drag the right stick to aim and fire.";
                else if(progress<33)guide="Dodge when an enemy winds up.";
                else if(progress<49)guide=special=="shield"?"Special raises your shield.":"Tap Special to use your equipped ability.";
            }
            if(Index==2 && !inArena)guide=progress<15?"Steer the banca with the left stick.":"";
            Game.UI.StageStatus(Juan.HP, Balance.health, special, boss, guide);
        }
        sealed class CameraFollow
        {
            readonly Camera cam;
            Vector3 center;
            float lead=1.85f;
            public CameraFollow(Camera c){cam=c;}
            public float LookAhead(float speed,float dt)
            {
                if(Mathf.Abs(speed)>.4f)lead=Mathf.MoveTowards(lead,Mathf.Sign(speed)*1.85f,dt*4);
                return lead;
            }
            public void Move(Vector2 target,float size,float dt,bool snap,float shake,float t)
            {
                cam.orthographicSize=snap?size:Mathf.Lerp(cam.orthographicSize,size,1-Mathf.Exp(-6*dt));
                var p=new Vector3(target.x,target.y,-10);
                center=Vector3.Lerp(center,p,snap?1:1-Mathf.Exp(-9*dt));
                cam.transform.position=center+new Vector3(Mathf.Sin(t*47),Mathf.Cos(t*51))*shake;
            }
        }
    }
}
