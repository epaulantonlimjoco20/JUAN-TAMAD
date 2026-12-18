using System.Collections;
using System.IO;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public partial class CampaignPlayTests
{
    static IEnumerator IslandFrame(string name)
    {
        if(!File.Exists("Temp/CaptureJuanIslandUpdate"))yield break;
        yield return new WaitForEndOfFrame();
        string folder=Application.isEditor ? "Verification/IslandUpdate/Editor" : "Verification/RiverUpdate/Player";
        Directory.CreateDirectory(folder);
        var shot=ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder,name+".png"),shot.EncodeToPNG());
        Object.Destroy(shot);
    }

    [UnityTest]
    public IEnumerator JuanUsesOriginalSpritesInMapAndCombat()
    {
        var save=Stage("mountain",false);
        save.attempt="";
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        var mapArt=GameObject.Find("Juan on the island").transform.Find("Artwork").GetComponent<SpriteRenderer>();
        bool MapCel(string id)=>Illustrations.Clip(id).frames.Any(frame=>Illustrations.SpriteFor(frame)==mapArt.sprite);
        Assert.That(MapCel("juan/map_idle_S"),Is.True);
        Assert.That(mapArt.GetComponentsInChildren<SpriteRenderer>(true),Has.Length.EqualTo(1));
        yield return IslandFrame("Juan overworld");

        Assert.That(Game.Input.Down("Move",36),Is.True);
        Game.Input.Drag("Move",36,Vector2.up);
        yield return Until(()=>MapCel("juan/map_walk_N"),"Rear-facing map art");
        Game.Input.Drag("Move",36,Vector2.left);
        yield return Until(()=>MapCel("juan/map_walk_W"),"Left-facing map art");
        Assert.That(mapArt.GetComponentsInChildren<SpriteRenderer>(true),Has.Length.EqualTo(1));
        Game.Input.Up("Move",36);

        Object.Destroy(Game.gameObject);
        yield return null;
        Stage("mountain",false);
        yield return SceneManager.LoadSceneAsync("Volcano");
        yield return StageReady("mountain");
        var actor=Game.StageUnderTest.Juan;
        var battleArt=actor.Art.renderer;
        Assert.That(battleArt.enabled && !battleArt.flipX,Is.True);
        Assert.That(battleArt.GetComponentsInChildren<SpriteRenderer>(true),Has.Length.EqualTo(1));
        yield return IslandFrame("Juan combat");

        Assert.That(Game.Input.Down("Dodge",37),Is.True);
        Game.Input.Up("Dodge",37);
        Assert.That(Game.Input.Down("Attack",38),Is.True);
        Game.Input.Up("Attack",38);
        yield return Until(()=>actor.Art.Clip.id.StartsWith("juan/shoot_dodge_"),"Dodge shot");
        Assert.That(actor.Art.Clip.frames.Any(frame=>Illustrations.SpriteFor(frame)==battleArt.sprite),Is.True);
        Assert.That(battleArt.GetComponentsInChildren<SpriteRenderer>(true),Has.Length.EqualTo(1));
        yield return IslandFrame("Juan dodge shot");
    }

    [UnityTest]
    public IEnumerator MapFeetRespectThePaintedObstaclesAndDepth()
    {
        var save=Stage("forest",false);
        save.attempt="";save.hasMapPosition=true;
        save.mapX=(103-600)*.02f;save.mapY=(300-166)*.02f;
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        Time.timeScale=1;
        var juan=GameObject.Find("Juan on the island").transform;
        var tree=GameObject.Find("Fruit tree roots").GetComponent<PolygonCollider2D>();
        var canopy=GameObject.Find("Fruit tree").GetComponent<SpriteRenderer>();
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        Assert.That(canopy.sprite.texture,Is.SameAs(scene.mapPlate.sprite.texture));
        Assert.That(canopy.enabled,Is.False);
        var center=scene.view.transform.position;
        Game.Input.Down("Move",MoveFinger);Game.Input.Drag("Move",MoveFinger,new Vector2(-.5f,1));
        for(int i=0;i<20;i++)
        {
            yield return null;
            Assert.That(tree.OverlapPoint(juan.position),Is.False);
            AssertExplorationView(scene);
        }
        Game.Input.Up("Move",MoveFinger);
        foreach(var uv in ForestPath.Take(3))yield return WalkIsland(juan,uv);
        var house=GameObject.Find("Orchard hut").GetComponent<SpriteRenderer>();
        Assert.That(house.enabled,Is.True);
        Assert.That(house.sortingOrder,Is.GreaterThan(juan.GetComponentInChildren<SpriteRenderer>().sortingOrder));
        foreach(var uv in ForestPath.Skip(3))yield return WalkIsland(juan,uv);
        yield return new WaitForSeconds(.35f);
        Assert.That(house.enabled,Is.False);
        Assert.That(Vector2.Distance(center,scene.view.transform.position),Is.GreaterThan(4));
        yield return IslandFrame("Exploring Haunted Forest");
    }

    [UnityTest]
    public IEnumerator PausedIslandStillCoversTheResizedScreen()
    {
        var save=Stage("forest",false);
        save.attempt="";save.hasMapPosition=true;save.mapX=-10.25f;save.mapY=2.65f;
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");yield return MapWalk();
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        Game.Pause();
        var foot=GameObject.Find("Juan on the island").transform;
        var start=foot.position;
        int width=Screen.width,height=Screen.height;
        var mode=Screen.fullScreenMode;
        bool window=Application.platform==RuntimePlatform.WindowsPlayer;
        try
        {
            foreach(int w in window?new[]{960,1080,1170,1200,960}:new[]{width})
            {
                if(window)
                {
                    Screen.SetResolution(w,540,FullScreenMode.Windowed);
                    yield return Until(()=>Screen.width==w && Screen.height==540,"Paused window resized");
                }
                yield return null;yield return new WaitForEndOfFrame();
                AssertExplorationView(scene);
                Assert.That(foot.position,Is.EqualTo(start));
                TestContext.Out.WriteLine($"Paused map covers {Screen.width}x{Screen.height}");
            }
        }
        finally { if(window)Screen.SetResolution(width,height,mode); }
    }

    [UnityTest]
    public IEnumerator RiverSubtitleMatchesTheMainMenuSubtitle()
    {
        Stage("river",false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Menu");
        var reference=Game.UI.Body.GetComponentsInChildren<Text>().Single(t=>t.text=="The Anting-Anting Chronicles");
        var font=reference.font;
        var size=reference.fontSize;
        var color=reference.color;
        var outline=reference.GetComponent<Outline>();
        var outlineColor=outline.effectColor;
        var outlineDistance=outline.effectDistance;
        Button("Play").onClick.Invoke();
        var caption=Game.UI.Body.GetComponentsInChildren<Text>().Single(t=>t.text=="Help Juan bring Pedro home");
        Assert.That(caption.font,Is.SameAs(font));
        Assert.That(caption.fontSize,Is.EqualTo(size));
        Assert.That(caption.color,Is.EqualTo(color));
        Assert.That(caption.GetComponent<Outline>().effectColor,Is.EqualTo(outlineColor));
        Assert.That(caption.GetComponent<Outline>().effectDistance,Is.EqualTo(outlineDistance));
        Assert.That(caption.transform.parent.GetComponent<Image>(),Is.Null);
        Assert.That(caption.preferredWidth,Is.LessThanOrEqualTo(caption.rectTransform.rect.width));
        yield return new WaitForSecondsRealtime(.35f);
        yield return IslandFrame("Help Juan bring Pedro home");
    }

    [UnityTest]
    public IEnumerator BancaSteersWhileTheRiderCanStillJumpAndDodge()
    {
        Stage("river",false);
        yield return SceneManager.LoadSceneAsync("LongRiver");yield return StageReady("river");
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        var run=Game.StageUnderTest;var rider=run.Juan;
        float start=run.BancaCenter;
        float offset=rider.Foot.x-start;
        Game.Input.Down("Move",MoveFinger);Game.Input.Drag("Move",MoveFinger,Vector2.right);
        yield return Until(()=>run.BancaCenter>start+.80f,"The joystick moves the deck");
        Assert.That(rider.Foot.x-run.BancaCenter,Is.EqualTo(offset).Within(.12f));
        Assert.That(rider.Grounded,Is.True);
        Assert.That(rider.Art.Clip.id,Does.Not.Contain("run"));
        var deck=scene.deck.attachedRigidbody;
        Game.Input.Drag("Move",MoveFinger,Vector2.up);
        yield return Until(()=>deck.position.y>1.55f,"Up reaches the water near the far bank");
        Assert.That(rider.Grounded,Is.True);
        Assert.That(rider.Foot.y-deck.position.y,Is.EqualTo(0).Within(.13f));
        Game.Input.Down("Jump",JumpFinger);
        yield return Until(()=>!rider.Grounded && rider.Foot.y>deck.position.y+.55f,"Jump while steering up");
        Game.Input.Up("Jump",JumpFinger);
        Game.Input.Drag("Move",MoveFinger,new Vector2(-1,-1).normalized);
        yield return Until(()=>run.BancaCenter<start && deck.position.y<-.55f,"Steer left and down together");
        yield return Until(()=>rider.Grounded,"Land on the descending deck");
        Game.Input.Drag("Move",MoveFinger,Vector2.down);
        yield return Until(()=>deck.position.y<-1.30f,"Down reaches the water near the foreground");
        Game.Input.Up("Move",MoveFinger);
        Assert.That(rider.Foot.y-deck.position.y,Is.EqualTo(0).Within(.13f));
        Game.Input.Down("Dodge",32);Game.Input.Up("Dodge",32);
        yield return Until(()=>rider.Art.Clip.id.Contains("dodge"),"Rider dodges independently");
        yield return new WaitForSeconds(.35f);
        Assert.That(rider.Grounded,Is.True);
        Assert.That(Mathf.Abs(rider.Foot.x-run.BancaCenter),Is.LessThan(.98f));
        Assert.That(scene.canoe.transform.parent,Is.SameAs(scene.deck.transform));

        Game.Input.Down("Move",MoveFinger);Game.Input.Drag("Move",MoveFinger,Vector2.right);
        yield return Until(()=>run.BancaCenter>14f,"The banca can cross beyond the starting area");
        Game.Input.Up("Move",MoveFinger);
        Assert.That(rider.Grounded,Is.True);
        Assert.That(scene.view.WorldToViewportPoint(scene.canoe.bounds.max).x,Is.LessThan(1));
        var sirena=run.SpawnOrdinaryForTest("r_sirena",new Vector2(run.BancaCenter-4.6f,4));
        var art=sirena.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        var ripple=sirena.transform.Find("Sirena waterline").GetComponent<SpriteRenderer>();
        var mask=scene.GetComponentInChildren<SpriteMask>();
        yield return null;
        Assert.That(art.maskInteraction,Is.EqualTo(SpriteMaskInteraction.VisibleOutsideMask));
        Assert.That(mask.transform.TransformPoint(mask.sprite.bounds.max).y,Is.EqualTo(run.RiverSurface).Within(.01f));
        Assert.That(ripple.transform.position.y,Is.EqualTo(run.RiverSurface).Within(.01f));
        Assert.That(sirena.Foot.y,Is.EqualTo(run.RiverSurface).Within(.06f));
        yield return IslandFrame("Sirena beside the banca");
    }

    [UnityTest]
    public IEnumerator BakunawaFiresLargeProjectilesInsteadOfTheCurledWave()
    {
        Stage("river",true);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return StageReady("river");
        var run=Game.StageUnderTest;
        var boss=run.EnemiesUnderTest.Single(e=>e.Boss);
        Projectiles.Bolt volley=null;
        yield return Until(()=>(volley=run.Bolts.BoltsUnderTest.FirstOrDefault(b=>b.live && b.owner==boss.SpawnId &&
            b.art.Clip.id=="r_fx/bakunawa_volley"))!=null,"Bakunawa launches a water volley");
        Assert.That(volley.radius,Is.EqualTo(.45f));
        Assert.That(volley.art.renderer.bounds.size.y,Is.GreaterThan(1.0f));
        Game.Input.Down("Move",MoveFinger);Game.Input.Drag("Move",MoveFinger,Vector2.up);
        Projectiles.Bolt surge=null;
        yield return Until(()=>(surge=run.Bolts.BoltsUnderTest.FirstOrDefault(b=>b.live && b.owner==boss.SpawnId &&
            b.art.Clip.id=="r_fx/bakunawa_surge"))!=null,"Bakunawa launches a low water blast");
        Game.Input.Up("Move",MoveFinger);
        Assert.That(surge.radius,Is.EqualTo(.65f));
        Assert.That(surge.art.renderer.bounds.size.y,Is.GreaterThan(1.5f));
        Assert.That(surge.p.y,Is.EqualTo(run.RiverSurface+.82f).Within(.01f));
        Assert.That(surge.v.x,Is.LessThan(0));
        Assert.That(run.Bolts.BoltsUnderTest.Any(b=>b.live && b.art.Clip.id=="r_fx/tidal_crest"),Is.False);
        yield return new WaitForSeconds(.45f);
        yield return IslandFrame("Bakunawa water blast");

        var phases=new[]
        {
            (hp:run.Config.bossHealth*2/3-1, art:"r_fx/bakunawa_moon", radius:.62f),
            (hp:run.Config.bossHealth/3-1, art:"r_fx/bakunawa_roar", radius:.71f)
        };
        foreach(var phase in phases)
        {
            run.Bolts.Clear(boss.SpawnId);
            boss.Damage(boss.HP-phase.hp,false);
            Projectiles.Bolt blast=null;
            yield return Until(()=>(blast=run.Bolts.BoltsUnderTest.FirstOrDefault(b=>b.live && b.owner==boss.SpawnId &&
                b.art.Clip.id==phase.art))!=null,"Bakunawa releases "+phase.art);
            Assert.That(blast.radius,Is.EqualTo(phase.radius));
            Assert.That(blast.art.renderer.bounds.size.y,Is.GreaterThan(1.5f));
        }
    }

    [UnityTest]
    public IEnumerator BakunawaKeepsTheBoatAndJuanOnTheLeftEvenWhenEnteringFromTheRight()
    {
        Stage("river",false);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return StageReady("river");
        var run=Game.StageUnderTest;
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        Game.Input.Down("Move",MoveFinger);
        Game.Input.Drag("Move",MoveFinger,Vector2.right);
        yield return Until(()=>run.BancaCenter>13.2f,"The route lets the banca reach the right side");
        run.Config.bossGate=1;
        yield return Until(()=>run.EnemiesUnderTest.Any(e=>e.Boss && e.Hittable),"Bakunawa rises");
        var boss=run.EnemiesUnderTest.Single(e=>e.Boss);
        var art=boss.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        Assert.That(run.Juan.Grounded,Is.True);
        Game.Input.Down("Jump",JumpFinger);
        yield return Until(()=>!run.Juan.Grounded,"Juan can jump at the arena boundary");
        Game.Input.Up("Jump",JumpFinger);
        Game.Input.Down("Dodge",75);Game.Input.Up("Dodge",75);
        float until=Time.time+.72f;
        while(Time.time<until)
        {
            Assert.That(scene.canoe.bounds.max.x,Is.LessThanOrEqualTo(run.ArenaCenter+.10f));
            Assert.That(run.Juan.Hurtbox.bounds.max.x,Is.LessThanOrEqualTo(run.ArenaCenter+.05f));
            Assert.That(art.bounds.min.x,Is.GreaterThan(run.ArenaCenter-.20f));
            yield return null;
        }
        Game.Input.Drag("Move",MoveFinger,Vector2.left);
        yield return Until(()=>run.BancaCenter<6.8f,"The banca can back away from the edge of the fight");
        Game.Input.Up("Move",MoveFinger);
        int hp=boss.HP;
        Assert.That(Game.Input.Down("Attack",76),Is.True);
        Game.Input.Drag("Attack",76,(boss.Center-run.Juan.Center).normalized);
        yield return Until(()=>boss.HP<hp,"Juan can hit Bakunawa by shooting from the left");
        Game.Input.Up("Attack",76);
    }

    [UnityTest]
    public IEnumerator RiverEnemiesUseTheNewPosesAndSirenaFiresAClearWaterOrb()
    {
        Stage("river",false);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return StageReady("river");
        var run=Game.StageUnderTest;
        var flyer=run.SpawnOrdinaryForTest("r_flying_aswang",new Vector2(8.8f,3.1f));
        var flyerArt=flyer.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        var poses=new System.Collections.Generic.HashSet<Rect>();
        float sampleUntil=Time.time+.85f;
        while(Time.time<sampleUntil)
        {
            Assert.That(flyerArt.sprite.texture.name,Is.EqualTo("river_aswang_poses"));
            poses.Add(flyerArt.sprite.rect);
            yield return null;
        }
        Assert.That(poses.Count,Is.GreaterThanOrEqualTo(4));
        yield return IslandFrame("Aswang in flight");
        flyer.Damage(99,false);

        var sirena=run.SpawnOrdinaryForTest("r_sirena",new Vector2(10,0));
        Projectiles.Bolt orb=null;
        yield return Until(()=>(orb=run.Bolts.BoltsUnderTest.FirstOrDefault(b=>b.live && b.owner==sirena.SpawnId))!=null,
            "Sirena releases an attack from the water");
        Assert.That(orb.art.Clip.id,Is.EqualTo("r_fx/volley_orb"));
        Assert.That(orb.art.Size,Is.EqualTo(.64f));
        yield return IslandFrame("Sirena water orb");
    }

    [UnityTest]
    public IEnumerator LegacyCombatSaveKeepsItsKeysWhenReturningToExplore()
    {
        var saved=Stage("river",false);
        saved.keys.Add("forest");saved.checkpoint="route";
        saved.equipped="piercing";
        string site=saved.Site("river");
        Assert.That(new CampaignStore(directory).Save(saved),Is.True);
        // Same version-2 shape as a campaign saved when pickups lived in combat scenes.
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Menu");
        Button("Play").onClick.Invoke();Button("Continue").onClick.Invoke();
        yield return StageReady("river");
        Assert.That(Game.Save.checkpoint,Is.EqualTo("route"));
        Assert.That(Game.UI.Body.Find("Actions/Special/Face").GetComponent<Image>().sprite.texture.name,Is.EqualTo("piercing"));
        Assert.That(Game.StageUnderTest.Root.GetComponentsInChildren<SpriteRenderer>(true).Any(r=>r.name.StartsWith("Keys/")),Is.False);
        Game.Pause();Button("Return to map").onClick.Invoke();Button("Return to map").onClick.Invoke();
        yield return MapWalk();
        Assert.That(Game.Save.Site("river"),Is.EqualTo(site));
        Assert.That(Game.Save.keys,Is.EquivalentTo(new[]{"forest"}));
        var art=Object.FindObjectsByType<SpriteRenderer>();
        Assert.That(art.Any(r=>r.name=="Keys/forest"),Is.False);
        Assert.That(art.Any(r=>r.name=="Keys/river"),Is.False);
        Assert.That(Game.UI.Body.Find("Collection counter/Count").GetComponent<Text>().text,Is.EqualTo("1/4"));
        Interact();yield return Until(()=>Game.Modal && Game.Input.Context==Context.Menu,"River loadout");
        Button("Big Blast").onClick.Invoke();Button("Enter stage").onClick.Invoke();
        yield return StageReady("river");
        Assert.That(new CampaignStore(directory).Load().equipped,Is.EqualTo("big_blast"));
        Assert.That(Game.UI.Body.Find("Actions/Special/Face").GetComponent<Image>().sprite.texture.name,Is.EqualTo("big_blast"));
    }

    [UnityTest]
    public IEnumerator StorybookRevealsOnlyReachedChaptersAndResetsOnNewGame()
    {
        var save=Stage("forest",false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Menu");
        Button("Play").onClick.Invoke();
        var caption=Game.UI.Body.GetComponentsInChildren<Text>().Single(t=>t.text=="Guide Juan through the haunted forest.");
        Assert.That(caption.font.name,Is.EqualTo("Carlito-Bold"));
        Assert.That(caption.preferredWidth,Is.LessThanOrEqualTo(caption.rectTransform.rect.width));
        Assert.That(caption.GetComponent<Outline>(),Is.Not.Null);
        yield return new WaitForSecondsRealtime(.35f);
        yield return IslandFrame("Forest story mode");
        Button("Storybook").onClick.Invoke();
        bool Has(string name)=>Game.UI.Body.GetComponentsInChildren<Button>().Any(b=>b.name==name);
        Assert.That(Has("Life in the bayan") && Has("The medallion") && Has("The empty house"),Is.True);
        Assert.That(Has("Beyond the roots") || Has("More") || Has("Previous"),Is.False);
        yield return IslandFrame("Reached chapters");
        Object.Destroy(Game.gameObject);yield return null;
        save=Stage("mountain",false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Reloaded");
        Button("Play").onClick.Invoke();Button("Storybook").onClick.Invoke();
        Assert.That(Has("More"),Is.True);Button("More").onClick.Invoke();
        Assert.That(Has("Previous") && Has("The Mangkukulam"),Is.True);
        Assert.That(Has("Juan Tanggol") || Has("Juan Tamad") || Has("More"),Is.False);
        Button("Back").onClick.Invoke();Button("New game").onClick.Invoke();Button("New game").onClick.Invoke();
        yield return Until(()=>Game && Game.Input.Ready && Game.Input.Context==Context.Comic,"New prologue");
        var saved=new CampaignStore(directory).Load();
        Assert.That(saved.stories,Is.Empty);Assert.That(saved.pendingStory,Is.EqualTo("prologue"));
        Assert.That(saved.keys,Is.Empty);
    }

    [UnityTest]
    public IEnumerator LiveLessonsUseJuanAndTheEquippedAbility()
    {
        var save=Stage("mountain",false);save.equipped="burning";
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Menu");
        Button("Settings").onClick.Invoke();Button("Controls").onClick.Invoke();
        var actor=Game.UI.Body.GetComponentsInChildren<Image>().Single(i=>i.name=="Juan demonstration");
        var area=actor.transform.parent;
        var fx=area.Find("Ability effect").GetComponent<Image>();
        var pause=area.Find("Overlay").gameObject;
        foreach(string action in new[]{"Move","Jump","Attack","Dodge","Special","Pause"})
        {
            Button("Learn "+action).onClick.Invoke();
            bool Cel(string id)=>Illustrations.Clip(id).frames.Any(f=>Illustrations.SpriteFor(f)==actor.sprite);
            switch(action)
            {
                case "Move":
                    var start=actor.rectTransform.anchoredPosition;
                    yield return new WaitForSecondsRealtime(.7f);
                    Assert.That(Cel("juan/walk_E") && actor.rectTransform.anchoredPosition.x>start.x+10,Is.True);
                    yield return Until(()=>actor.rectTransform.localScale.x<0,"Juan turns during the Move lesson");
                    Assert.That(actor.rectTransform.TransformVector(Vector3.right).x,Is.LessThan(0));
                    break;
                case "Jump":
                    yield return Until(()=>Cel("juan/jump_takeoff_E") || Cel("juan/jump_apex_E"),"Jump");
                    yield return Until(()=>Cel("juan/jump_apex_E"),"Jump apex");
                    yield return IslandFrame("Lesson Jump");
                    yield return Until(()=>Cel("juan/land_E"),"Land");break;
                case "Dodge":yield return Until(()=>Cel("juan/dodge_E"),"Dodge");break;
                case "Attack":
                    yield return Until(()=>fx.enabled && fx.sprite==Illustrations.SpriteFor(Illustrations.Clip("juan/lazy_blast_E").frames[0]),"Released projectile");break;
                case "Special":
                    Assert.That(Button("Learn Special").transform.Find("Icon").GetComponent<Image>().sprite.texture.name,Is.EqualTo("burning"));
                    yield return Until(()=>Cel("juan/burning_cast_E"),"Equipped cast");
                    yield return Until(()=>fx.enabled && Illustrations.Clip("juan/burning_bolt_E").frames.Any(f=>fx.sprite==Illustrations.SpriteFor(f)),"Burning projectile");break;
                case "Pause":yield return Until(()=>pause.activeSelf,"Paused card");break;
            }
            Assert.That(actor.GetComponentsInChildren<Image>(true),Has.Length.EqualTo(1),action+" artwork");
            if(action!="Jump")yield return IslandFrame("Lesson "+ControlPlacement.Label(action).Replace("/","-"));
        }
        Button("Customize").onClick.Invoke();
        var preview=Game.UI.Body.GetComponentsInChildren<ControlPositionDrag>().Single(p=>p.ActionName=="Special");
        Assert.That(preview.transform.Find("Face").GetComponent<Image>().sprite.texture.name,Is.EqualTo("burning"));
        Assert.That(preview.GetComponent<FingerControl>(),Is.Null);
        yield return IslandFrame("Interactive HUD layout");
    }

    [UnityTest]
    public IEnumerator EachEquippedIconAndCooldownMatchesTheCombatActor()
    {
        foreach(string ability in Campaign.Abilities)
        {
            if(Game){Object.Destroy(Game.gameObject);yield return null;}
            var save=Stage("mountain",false);save.equipped=ability;
            Assert.That(new CampaignStore(directory).Save(save),Is.True);
            yield return SceneManager.LoadSceneAsync("Volcano");yield return StageReady("mountain");
            var actor=Game.StageUnderTest.Juan;
            var body=Game.UI.Body;var actions=body.Find("Actions");
            Assert.That(body.Find("Collection counter") || body.Find("Special status"),Is.False);
            Assert.That(actions.Find("Special/Face").GetComponent<Image>().sprite.texture.name,Is.EqualTo(ability));
            Image Sweep(string action)=>actions.Find(action+"/Cooldown sweep").GetComponent<Image>();
            Text Number(string action)=>actions.Find(action+"/Countdown").GetComponent<Text>();
            Game.Input.Down("Jump",31);
            yield return Until(()=>!actor.CanJump && Sweep("Jump").fillAmount>0,"Jump unavailable until landing");
            Assert.That(Number("Jump").text,Is.Not.Empty);
            Game.Input.Up("Jump",31);
            yield return Until(()=>actor.CanJump && !Sweep("Jump").enabled,"Landing clears jump");
            Game.Input.Down("Dodge",32);Game.Input.Up("Dodge",32);
            yield return Until(()=>actor.DodgeRemaining>0 && Sweep("Dodge").enabled,"Dodge cooldown");
            Assert.That(Sweep("Dodge").fillAmount,Is.EqualTo(actor.DodgeRemaining/actor.DodgeCooldownLength).Within(.04f));
            yield return Until(()=>actor.DodgeRemaining==0 && Number("Dodge").text=="","Dodge ready");
            Game.Input.Down("Special",33);Game.Input.Up("Special",33);
            yield return Until(()=>actor.Recharge>0 && Number("Special").text!="","Cast "+ability);
            Assert.That(Sweep("Special").fillAmount,Is.EqualTo(actor.Recharge/actor.SpecialCooldownLength).Within(.015f));
            if(ability=="burning")yield return IslandFrame("Equipped burning cooldown");
            float before=actor.Recharge;Game.Pause();
            yield return new WaitForSecondsRealtime(.12f);
            Assert.That(actor.Recharge,Is.EqualTo(before));
            Button("Resume").onClick.Invoke();yield return Until(()=>!Game.Modal && Game.Input.Ready,"Resumed");
            Assert.That(Game.UI.Body.Find("Actions/Special/Countdown").GetComponent<Text>().text,Is.Not.Empty);
            Time.timeScale=4;
            yield return Until(()=>actor.CanCast && actor.Recharge==0,"Equipped cooldown completes",8);
            Assert.That(Game.UI.Body.Find("Actions/Special/Countdown").GetComponent<Text>().text,Is.Empty);
            Assert.That(Game.UI.Body.Find("Actions/Special/Unavailable").GetComponent<Image>().enabled,Is.False);
            Time.timeScale=1;
        }
    }
}
