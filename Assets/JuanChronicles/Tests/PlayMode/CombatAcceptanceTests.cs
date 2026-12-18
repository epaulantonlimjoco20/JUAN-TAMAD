using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

public partial class CampaignPlayTests
{
    [Serializable] sealed class AtlasProbeFrame { public int page,x,y,w,h; public float width; }
    [Serializable] sealed class AtlasProbeTrack { public AtlasProbeFrame[] frames; }
    [Serializable] sealed class AtlasProbeBinding { public string id; public int track; }
    [Serializable] sealed class AtlasProbeData
    {
        public string[] sheets;
        public AtlasProbeTrack[] tracks;
        public AtlasProbeBinding[] bindings;
    }
    static AtlasProbeData probeAtlas;
    static AtlasProbeFrame CheckAtlasFrame(SpriteRenderer renderer,string id,float phase)
    {
        if(probeAtlas==null)
            probeAtlas=JsonUtility.FromJson<AtlasProbeData>(Resources.Load<TextAsset>("Chronicles/JTPlayback").text);
        var binding=probeAtlas.bindings.Single(item=>item.id==id);
        var samples=probeAtlas.tracks[binding.track].frames;
        var f=samples[Mathf.RoundToInt(Mathf.Clamp01(phase)*(samples.Length-1))];
        var texture=renderer.sprite.texture;
        Assert.That(texture.name,Is.EqualTo(probeAtlas.sheets[f.page]),id);
        float sx=texture.width/2048f,sy=texture.height/2048f;
        Assert.That(renderer.sprite.rect,Is.EqualTo(new Rect(f.x*sx,f.y*sy,f.w*sx,f.h*sy)),id);
        return f;
    }

    [UnityTest]
    public IEnumerator BayanSeparatesEnemyArtAndGroundFromTheBackground()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var run=Game.StageUnderTest;
        run.Juan.Body.position=new Vector2(7.5f,.04f);
        var enemy=run.SpawnOrdinaryForTest("v_tiktik",new Vector2(10.6f,2.8f));
        var art=enemy.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        var frame=CheckAtlasFrame(art,"v_tiktik/entry",0);
        Assert.That(art.bounds.size.x,Is.EqualTo(frame.width*1.14f*EnemyActor.ReadabilityScale("v_tiktik")).Within(.002f));
        Assert.That(art.sharedMaterial,Is.SameAs(Illustrations.Ink));
        var ground=Object.FindAnyObjectByType<ChronicleScene>().ground;
        var tile=ground.GetComponentInChildren<SpriteRenderer>();
        Assert.That(tile.sprite.name,Is.EqualTo("bayan-ground"));
        Assert.That(art.sortingOrder,Is.GreaterThan(tile.sortingOrder));
    }

    [UnityTest]
    public IEnumerator RiverWaterlineAndTouchPadsFitTheLandscapeDisplay()
    {
        Stage("river",true);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return StageReady("river");
        var game=Game;
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        float waterline=game.StageUnderTest.RiverSurface;
        int originalWidth=Screen.width,originalHeight=Screen.height;
        var originalMode=Screen.fullScreenMode;
        bool window=Application.platform==RuntimePlatform.WindowsPlayer;
        var sizes=window?new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(2160,1080),
            new Vector2Int(2340,1080),new Vector2Int(2400,1080),new Vector2Int(2520,1080),new Vector2Int(2560,1600),new Vector2Int(960,720)}:
            new[]{new Vector2Int(originalWidth,originalHeight)};
        var corners=new Vector3[4];
        try
        {
            foreach(var size in sizes)
            {
                if(window)
                {
                    Screen.SetResolution(size.x,size.y,FullScreenMode.Windowed);
                    yield return Until(()=>Screen.width==size.x && Screen.height==size.y,"Player size "+size);
                }
                foreach(float scale in new[]{Preferences.MinControlSize, Preferences.MaxControlSize})
                {
                    foreach (string action in ControlPlacement.Actions)
                        game.Prefs.placement.Adjust(action, scale, Preferences.DefaultControlOpacity);
                    game.StageUnderTest.DrawHud();
                    yield return null;yield return null;
                    var pads=game.UI.Body.GetComponentsInChildren<FingerControl>();
                    Assert.That(pads,Has.Length.EqualTo(6));
                    Assert.That(scene.view.rect,Is.EqualTo(new Rect(0,0,1,1)),"The world draws behind the touch controls");
                    var water=scene.view.WorldToScreenPoint(new Vector3(9.5f,waterline));
                    Assert.That(water.y,Is.GreaterThan(Screen.height*.19f),"The central waterline stays in view");
                    var safeBounds = new Vector3[4];
                    game.UI.Safe.GetWorldCorners(safeBounds);
                    foreach(var pad in pads)
                    {
                        ((RectTransform)pad.transform).GetWorldCorners(corners);
                        float expected=(safeBounds[2].y-safeBounds[0].y)*ControlPlacement.Size(pad.action)*scale/720f;
                        Assert.That(corners[2].y-corners[0].y,Is.EqualTo(expected).Within(2),pad.action+" is sized from usable screen height");
                        pad.hit.GetWorldCorners(corners);
                        Assert.That(corners[0].x,Is.GreaterThanOrEqualTo(safeBounds[0].x-1));
                        Assert.That(corners[0].y,Is.GreaterThanOrEqualTo(safeBounds[0].y-1));
                        Assert.That(corners[2].x,Is.LessThanOrEqualTo(safeBounds[2].x+1));
                        Assert.That(corners[2].y,Is.LessThanOrEqualTo(safeBounds[2].y+1));
                        Assert.That(FingerControl.Contains(pad.hit,water,null),Is.False,
                            "The touch controls leave the central route clear");
                    }
                    TestContext.Out.WriteLine($"{Application.platform} {Screen.width}x{Screen.height}, control scale {scale:F1}, waterline {water.y:F0}px.");
                }
            }
        }
        finally
        {
            if(window)Screen.SetResolution(originalWidth,originalHeight,originalMode);
        }
    }

    [UnityTest]
    public IEnumerator EquippedSpecialUsesItsCastAndOnlyItsOwnDamageRules([ValueSource(typeof(Campaign),nameof(Campaign.Abilities))] string ability)
    {
        var saved=Stage("mountain",false);saved.equipped=ability;
        Assert.That(new CampaignStore(directory).Save(saved),Is.True);
        yield return SceneManager.LoadSceneAsync("Volcano");yield return StageReady("mountain");
        var game=Game;var run=game.StageUnderTest;var juan=run.Juan;
        int ordinary=0,explosions=0;EnemyActor first=null,second=null;
        void Targets()
        {
            first=run.SpawnOrdinaryForTest("f_aswang",juan.Foot+Vector2.right*2.2f);
            second=run.SpawnOrdinaryForTest("f_aswang",juan.Foot+Vector2.right*3.6f);
            // One actor can expose two colliders to the same swept bolt.
            var extra=first.gameObject.AddComponent<BoxCollider2D>();extra.isTrigger=true;
            extra.offset=Vector2.up*.8f;extra.size=new Vector2(.6f,1.4f);
            Physics2D.SyncTransforms();
        }
        juan.Art.Marker+=(marker,cel)=>
        {
            if(marker=="release_shot")ordinary++;
            if(marker=="spawn_big_blast"){explosions++;Targets();}
        };
        game.Input.Down("Special",80);game.Input.Up("Special",80);
        yield return Until(()=>juan.Recharge>0,"Special activation");
        Assert.That(ordinary,Is.Zero,"Separate Special control has no ordinary shot");
        float expectedCooldown=ability switch { "shield"=>6f, "big_blast"=>16f, _=>11f };
        Assert.That(juan.SpecialCooldownLength,Is.EqualTo(expectedCooldown));
        if(ability=="shield")
        {
            Assert.That(juan.Shielded,Is.True);
            juan.Hit(9001,1);juan.Hit(9001,1);
            Assert.That(!juan.Shielded && juan.HP==3,Is.True);
            yield return new WaitForSeconds(.22f);
            juan.Hit(9001,1);Assert.That(juan.HP,Is.EqualTo(3));
            juan.Hit(9002,1);Assert.That(juan.HP,Is.EqualTo(2));
            yield break;
        }
        if(ability=="big_blast")
        {
            yield return Until(()=>first && second && first.HP==0 && second.HP==0,"Both enemies in the blast are hit");
            Assert.That(explosions,Is.EqualTo(1));
            yield break;
        }
        Targets();
        if(ability=="piercing")
        {
            yield return Until(()=>first.HP==3 && second.HP==3,"First automatic shot pierces both targets");
            Assert.That(ordinary,Is.EqualTo(1),"The first bolt hits each enemy exactly once");
        }
        else
        {
            yield return Until(()=>first.HP==3,"The first automatic shot sets the nearest target burning");
            Assert.That(ordinary,Is.EqualTo(1));
            Assert.That(second.HP,Is.EqualTo(4),"The burning bolt stops on its first target");
            var ink=first.transform.Find("Artwork").GetComponent<SpriteRenderer>();
            Assert.That(ink.sharedMaterial,Is.SameAs(Illustrations.BurningInk));
            // Keep the target ticking while taking it out of the projectile collision filter.
            first.gameObject.layer=0;
            yield return Until(()=>first.HP==2,"First burn tick");
            yield return Until(()=>first.HP==0,"Last lethal burn tick");
            Assert.That(ink.sharedMaterial,Is.SameAs(Illustrations.Ink));
        }
        yield return Until(()=>ordinary>=5,"Automatic fire continues without an attack input");
        Assert.That(juan.SpecialTime,Is.GreaterThan(3));
        Game.Pause();
        int pausedCount=ordinary;
        float remaining=juan.SpecialTime;
        yield return new WaitForSecondsRealtime(.35f);
        Assert.That(ordinary,Is.EqualTo(pausedCount));
        Assert.That(juan.SpecialTime,Is.EqualTo(remaining));
        Button("Resume").onClick.Invoke();
        yield return Until(()=>juan.SpecialTime==0,"The eight-second window expires");
        yield return new WaitForSeconds(.42f);
        int finishedCount=ordinary;
        yield return new WaitForSeconds(.65f);
        Assert.That(ordinary,Is.EqualTo(finishedCount));
        Assert.That(run.Bolts.BoltsUnderTest.Any(bolt=>bolt.live && bolt.player && bolt.buff==""),Is.False);
        Assert.That(juan.Recharge,Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator JuanCanChangeGaitAndAimWithoutRepeatingTheRelease()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        Game.Pause();
        var holder=new GameObject("Juan animation probe");
        try
        {
            var reel=new ReelPlayer(holder.transform,12);
            int count=0;
            reel.Marker+=(marker,cel)=>{if(marker=="release_shot")count++;};
            reel.Play("juan/shoot_walk_E");
            reel.Tick(.12f);
            Assert.That(count,Is.Zero);
            reel.Reskin("juan/shoot_run_NE");
            reel.Tick(.12f);
            Assert.That(count,Is.EqualTo(1));
            reel.Reskin("juan/shoot_dodge_N");
            reel.PosePhase=1;
            reel.Tick(.04f);
            CheckAtlasFrame(reel.renderer,"juan/shoot_dodge_N",1);
            reel.Tick(.3f);
            Assert.That(count,Is.EqualTo(1));
            Assert.That(reel.Done,Is.True);
        }
        finally { Object.Destroy(holder); }
    }

    static readonly string[][] ActorsByStage={
        new[]{"v_tiktik","v_tiyanak","v_manananggal","v_tikbalang"},
        new[]{"f_aswang","f_flying_aswang","f_forest_tiktik","f_duwende","f_kapre"},
        new[]{"r_shokoy","r_flying_aswang","r_sirena","r_bakunawa"},
        new[]{"mangkukulam"}
    };

    static void WatchReaction(EnemyActor actor,SpriteRenderer drawing,string clip)
    {
        var reel=Illustrations.Clip(clip);
        float time=0;
        foreach(var frame in reel.frames)
        {
            CheckAtlasFrame(drawing,clip,time/reel.length);
            actor.Tick(frame.duration);
            time+=frame.duration;
        }
    }

    [UnityTest]
    public IEnumerator EveryActorDrawsItsHurtAndLethalSequences([ValueSource(nameof(RouteStages))] string stage)
    {
        Stage(stage,false);
        int chapter=Campaign.Index(stage);
        yield return SceneManager.LoadSceneAsync(SceneNames[chapter]);
        yield return StageReady(stage);
        var game=Game;var run=game.StageUnderTest;
        game.Pause();
        var prefab=Object.FindAnyObjectByType<ChronicleScene>().enemyPrefab;
        int serial=400;
        foreach(string kind in ActorsByStage[chapter])
        {
            var actor=Object.Instantiate(prefab,run.Root);
            bool boss=kind==ActorsByStage[chapter].Last();
            Vector2 foot=run.Juan.Foot+new Vector2(4,EnemyActor.IsFlyer(kind)?2.8f:0);
            actor.Prepare(run,kind,foot,boss,++serial);
            for(int step=0;step<240 && !actor.Targetable;step++)actor.Tick(1f/60);
            var drawing=actor.transform.Find("Artwork").GetComponent<SpriteRenderer>();
            Assert.That(actor.Targetable && drawing.enabled,Is.True,kind+" after arrival");
            string side=chapter==2?"_W":"";
            string hurt=chapter==0?"hit":"hurt";
            actor.Damage(1,false);
            WatchReaction(actor,drawing,kind+"/"+hurt+side);
            float lastHeight=actor.Foot.y;
            actor.Damage(999,false);
            if(kind=="v_tiktik" || kind=="v_manananggal")
                Assert.That(actor.Foot.y,Is.EqualTo(lastHeight).Within(.001f),"No teleport at the start of the fall");
            Assert.That(actor.Targetable,Is.False,kind+" damage lock");
            string death=chapter!=2?"death":kind=="r_shokoy"?"sink":"defeat";
            WatchReaction(actor,drawing,kind+"/"+death+side);
            if(kind=="mangkukulam")
            {
                WatchReaction(actor,drawing,"eclipse/revive");
                Assert.That(actor.Foot,Is.EqualTo(foot));Assert.That(actor.HP,Is.EqualTo(100));
                // The first recovery has poise. Let it expire before checking Eclipse's actual hurt drawing.
                for(int step=0;step<90;step++)actor.Tick(1f/60);
                actor.Damage(1,false);
                WatchReaction(actor,drawing,"eclipse/hurt");
                actor.Damage(999,false);
                WatchReaction(actor,drawing,"eclipse/death");
                WatchReaction(actor,drawing,"eclipse/disappear");
            }
            else if(chapter!=2) WatchReaction(actor,drawing,kind+"/disappear");
            Assert.That(actor.Finished && !actor.gameObject.activeSelf,Is.True,kind+" no remaining body or shadow");
            Object.Destroy(actor.gameObject);
        }
    }

    [UnityTest]
    public IEnumerator TiyanakLandsAfterItsPounceIsInterrupted()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var run=Game.StageUnderTest;
        var start=run.Juan.Foot+Vector2.right*5;
        start.y=run.LandingSurface(start+Vector2.up);
        var enemy=run.SpawnOrdinaryForTest("v_tiyanak",start);
        foreach(int damage in new[]{1,99})
        {
            yield return Until(()=>enemy.Foot.y>start.y+.43f,"Tiyanak leaves the road during a claw pounce");
            float hitAt=enemy.Foot.x;
            enemy.Damage(damage,false);
            yield return Until(()=>Mathf.Abs(enemy.Foot.y-start.y)<.02f,"Interrupted pounce lands on the road",1);
            Assert.That(enemy.Foot.x,Is.EqualTo(hitAt).Within(.04f),"The interrupted claw stops advancing");
            Assert.That(enemy.HP>0,Is.EqualTo(damage==1));
        }
    }

    [UnityTest]
    public IEnumerator AWallCannotGroundJuanAndASolidCeilingStopsHisJump()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");yield return StageReady("bayan");
        var run=Game.StageUnderTest;var hero=run.Juan;float x=hero.Foot.x;
        BoxCollider2D Solid(string name,Vector2 center,Vector2 size)
        {
            var go=new GameObject(name);go.transform.SetParent(run.Root,false);go.layer=StageRun.WorldLayer;
            go.transform.position=center;
            var c=go.AddComponent<BoxCollider2D>();c.size=size;c.sharedMaterial=run.Grip;return c;
        }
        var ceiling=Solid("QA low stone ceiling",new Vector2(x,2.5f),new Vector2(2.5f,.25f));
        var wall=Solid("QA vertical stone",new Vector2(x+3.5f,3.5f),new Vector2(.5f,7));
        Physics2D.SyncTransforms();
        Game.Input.Down("Jump",82);
        float top=hero.Foot.y;var step=new WaitForFixedUpdate();
        for(int i=0;i<55;i++){yield return step;top=Mathf.Max(top,hero.Foot.y);}
        Game.Input.Up("Jump",82);
        Assert.That(top,Is.InRange(.65f,ceiling.bounds.min.y-hero.Hurtbox.size.y+.035f));
        Assert.That(hero.Grounded,Is.True);
        hero.Body.position=new Vector2(wall.bounds.min.x-hero.Hurtbox.size.x/2-.008f,4);
        hero.Body.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();
        Game.Input.Down("Move",83);Game.Input.Drag("Move",83,Vector2.right);
        for(int i=0;i<11;i++){yield return step;Assert.That(hero.Grounded,Is.False,"Airborne against a wall");}
        Game.Input.Up("Move",83);
        Assert.That(hero.Foot.x,Is.LessThan(wall.bounds.min.x-.27f));
    }

    [Serializable] sealed class RetrySample
    {
        public int retry,renderers,listeners,eventSystems,managers;
        public long allocatedBytes;
    }
    [Serializable] sealed class RetryEvidence
    {
        public string editor,graphics,scope;
        public List<RetrySample> samples=new List<RetrySample>();
    }
    [UnityTest]
    public IEnumerator FiveEncounterRetriesPreserveServiceAndActorCounts()
    {
        Stage("forest",true);
        yield return SceneManager.LoadSceneAsync("HauntedForest");
        var results=new RetryEvidence{editor=Application.unityVersion,graphics=SystemInfo.graphicsDeviceName,
            scope="Unity process allocation sampled at the grounded boss checkpoint after each retry"};
        for(int i=0;i<=5;i++)
        {
            yield return StageReady("forest");
            var run=Game.StageUnderTest;
            var sample=new RetrySample{retry=i,renderers=Object.FindObjectsByType<SpriteRenderer>().Length,
                listeners=Object.FindObjectsByType<AudioListener>().Length,eventSystems=Object.FindObjectsByType<EventSystem>().Length,
                managers=Object.FindObjectsByType<ChronicleGame>().Length,allocatedBytes=Profiler.GetTotalAllocatedMemoryLong()};
            results.samples.Add(sample);
            Assert.That(sample.managers,Is.EqualTo(1));Assert.That(sample.listeners,Is.EqualTo(1));
            Assert.That(sample.eventSystems,Is.EqualTo(1));Assert.That(run.EnemiesUnderTest.Count(e=>e.Boss),Is.EqualTo(1));
            Assert.That(run.Bolts.BoltsUnderTest.Any(b=>b.live),Is.False);
            if(i>0)Assert.That(sample.renderers,Is.EqualTo(results.samples[1].renderers),"Actor and scenery renderers after retry");
            if(i==5)break;
            run.Juan.Hit(938+i,99,true);
            yield return Until(()=>Game.Modal && !Game.Busy,"Defeat");
            Button("Retry").onClick.Invoke();
        }
#if UNITY_EDITOR
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/Editor-retries.json",JsonUtility.ToJson(results,true));
#endif
    }
}
