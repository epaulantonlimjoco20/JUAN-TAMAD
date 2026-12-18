using System;
using System.Collections;
using System.IO;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public partial class CampaignPlayTests
{
    static readonly string[] KeySites = Campaign.Stages.SelectMany(stage =>
        Enumerable.Range(1, 3).Select(i => stage + "-" + i)).ToArray();
    static readonly string[] SceneNames = { "BurningBayan", "HauntedForest", "LongRiver", "Volcano" };
    const int MoveFinger = 41, JumpFinger = 42;
    static Vector2[] MapPoints(params int[] xy)
    {
        return Enumerable.Range(0,xy.Length/2).Select(i=>new Vector2(xy[2*i]/1200f,xy[2*i+1]/600f)).ToArray();
    }
    static readonly Vector2[] ErrandPath=MapPoints(125,518,129,480,85,438,58,413,52,395,69,350,60,311,
        64,295,91,254,63,210,72,187,83,176,94,173,103,171);
    static readonly Vector2[] ForestPath=MapPoints(103,171,112,169,120,165,126,162,139,161,148,166,163,184,
        178,196,233,219,254,231,266,251,
        271,274,281,290,305,307,321,327,333,353,345,365,356,375,366,381,375,388,386,395,400,401,
        420,405,431,409,445,408);
    static readonly Vector2[] RiverPath=MapPoints(445,408,455,411,472,408,504,401,539,385,564,362,594,342,621,323,
        632,305,628,285,608,266,594,242,578,220,554,203,528,185,501,170,499,157,516,149,554,149,579,150,597,141,613,123);
    static readonly Vector2[] VolcanoPath=MapPoints(836,367,867,367,895,372,912,368,925,352,950,347,967,337,
        967,330,950,321,917,313,895,301,889,289,903,279,932,268,948,255,954,238,971,219,971,204,965,194,980,181,993,172);
    static readonly Vector2[] BayanShorePath=MapPoints(141,529,153,538,161,543,173,545,183,548,207,551,233,551,
        248,550,262,552,280,552,290,551,303,550,316,549);

    static IEnumerator StageReady(string stage)
    {
        yield return Until(() => Game && !Game.Busy && !Game.Modal && Game.Input.Ready &&
            Game.Input.Context == Context.Stage && Game.Save.attempt == stage, stage + " controls");
        var hero = Object.FindAnyObjectByType<JuanActor>();
        yield return Until(() => hero && hero.Grounded, stage + " starting ground");
    }

    [UnityTest]
    public IEnumerator EncounterDialogueAdvancesOnceAndSurvivesCheckpointRetry()
    {
        var campaign=Stage("bayan",true);
        const string exchange="bayan-intro";
        campaign.heard.Remove(exchange);
        Assert.That(new CampaignStore(directory).Save(campaign),Is.True);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return Until(()=>Game && Game.StageUnderTest!=null && !Game.Busy && Game.Modal &&
            Game.Input.Context==Context.Comic && Game.Input.Ready,"Tikbalang speaks at the kubo");
        var game=Game;
        var lines=Illustrations.Dialogue.exchanges.Single(e=>e.id==exchange).lines;
        string Visible(string name)=>game.UI.Body.Find("Landscape layout/Encounter dialogue/"+name).GetComponent<Text>().text;
        Assert.That(Visible("Speaker"),Is.EqualTo(lines[0].speaker));
        Assert.That(Visible("Speech"),Is.EqualTo(lines[0].text));
        var first=Button("Next");
        first.onClick.Invoke();first.onClick.Invoke();
        Assert.That(Visible("Speech"),Is.EqualTo(lines[1].text));
        var hero=game.StageUnderTest.Juan;Vector2 foot=hero.Foot;
        game.Pause();Button("Resume").onClick.Invoke();
        yield return Until(()=>game.Input.Ready && game.Input.Context==Context.Comic,"Return to the same line");
        Assert.That(Visible("Speech"),Is.EqualTo(lines[1].text));Assert.That(hero.Foot,Is.EqualTo(foot));
        CaptureStage("Kubo-conversation");yield return null;
        Button("Skip").onClick.Invoke();
        Button("Skip story").onClick.Invoke();
        yield return Until(()=>game.Input.Ready && !game.Modal,"Resume the fight");
        Assert.That(new CampaignStore(directory).Load().heard.Count(id=>id==exchange),Is.EqualTo(1));
        hero.Hit(6771,9,true);
        yield return Until(()=>game.Modal && !game.Busy,"Defeat");
        Button("Retry").onClick.Invoke();yield return StageReady("bayan");
        yield return new WaitForSeconds(.4f);
        Assert.That(game.Input.Context,Is.EqualTo(Context.Stage));
        Assert.That(game.Modal,Is.False);
    }

    static void CaptureStage(string stage)
    {
#if UNITY_EDITOR
        if (Application.isBatchMode) return;
        string folder = Path.GetFullPath("Verification/Editor-frames");
        Directory.CreateDirectory(folder);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, stage + ".png"));
#endif
    }

    [UnityTest]
    public IEnumerator ForestClearingOpensThePaintedRoadToLongRiver()
    {
        var save=Stage("forest",false);
        save.attempt="";
        save.hasMapPosition=true;
        save.mapX=(445-600)*.02f;
        save.mapY=(300-408)*.02f;
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        var hero=GameObject.Find("Juan on the island").transform;
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        Assert.That(scene.mapPlate.sharedMaterial.IsKeywordEnabled("FOREST_TRAIL"),Is.False);
        Game.Input.Down("Move",MoveFinger);
        Game.Input.Drag("Move",MoveFinger,Vector2.right);
        yield return new WaitForSecondsRealtime(.3f);
        Game.Input.Up("Move",MoveFinger);
        Assert.That(Game.Input.Context,Is.EqualTo(Context.Map));
        Assert.That(hero.position.x,Is.GreaterThan(save.mapX+.01f),"Juan must actually reach the locked end of the road");
        Assert.That(hero.position.x,Is.LessThanOrEqualTo((449-600)*.02f));
        CaptureStage("Forest entrance locked");
        yield return null;
        save=Game.Save;
        save.Begin("forest","shield");
        save.Win("forest");
        save.FinishStory("captives");
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        Object.Destroy(Game.gameObject);
        yield return null;
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        hero=GameObject.Find("Juan on the island").transform;
        scene=Object.FindAnyObjectByType<ChronicleScene>();
        var material=scene.mapPlate.sharedMaterial;
        Assert.That(material.IsKeywordEnabled("FOREST_TRAIL"),Is.True);
        Assert.That(material.GetTexture("_ForestTrail"),Is.SameAs(Illustrations.Texture("Maps/cleared_trail_3")));
        Assert.That(Illustrations.Scenery.IsKeywordEnabled("FOREST_TRAIL"),Is.False);
        foreach(var point in RiverPath.Take(11))yield return WalkIsland(hero,point);
        yield return WalkIsland(hero,MapPoints(600,253)[0]);
        yield return new WaitForSecondsRealtime(.35f);
        CaptureStage("Forest trail bend");
        yield return null;
        foreach(var point in RiverPath.Skip(11))yield return WalkIsland(hero,point);
        yield return new WaitForSecondsRealtime(.35f);
        CaptureStage("Forest trail to river");
        yield return null;
        Assert.That(Game.Save.unlockedStages,Does.Contain("river"));
        foreach(var point in RiverPath.Reverse())yield return WalkIsland(hero,point);
    }

    [UnityTest]
    public IEnumerator PhysicalKeyCanBeReachedWithBaselineMovement([ValueSource(nameof(KeySites))] string site)
    {
        var stage = site.Split('-')[0];
        var campaign = Stage(stage, false);
        campaign.sites.Find(s => s.stage == stage).site = site;
        var route=new[]{ErrandPath,ForestPath,RiverPath,VolcanoPath}[Campaign.Index(stage)];
        campaign.attempt="";
        campaign.hasMapPosition=true;
        campaign.mapX=(route[0].x-.5f)*24;campaign.mapY=(.5f-route[0].y)*12;
        Assert.That(new CampaignStore(directory).Save(campaign),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        var hero=GameObject.Find("Juan on the island").transform;
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        Assert.That(scene.GetComponentsInChildren<SpriteRenderer>(true).Any(r=>r.name.StartsWith("Keys/")),Is.False);
        Game.Collection();
        Assert.That(Game.UI.Body.GetComponentsInChildren<Text>().Any(t=>t.name=="Clue" ||
            Campaign.Names.Contains(t.text)),Is.False);
        Button("Close keys").onClick.Invoke();
        yield return MapWalk();
        // Approach the region normally, then take the optional painted lane.
        if(stage=="forest" || stage=="river" || stage=="mountain" && !site.EndsWith("-1"))
            foreach(var point in route)yield return WalkIsland(hero,point);
        Assert.That(Game.Save.keys,Does.Not.Contain(stage),"The main route leaves the key optional");
        var detour=stage=="bayan"?BayanShorePath:
            stage=="forest"?MapPoints(441,416,437,426,427,439,437,426,450,433):
            stage=="river"?MapPoints(612,112,602,106,602,98,614,98,621,105):
            site.EndsWith("-1")?MapPoints(830,364,830,357,831,350):MapPoints(982,167,971,174,961,183,954,190,946,183);
        foreach(var point in detour)
        {
            Assert.That(MapObjective().text.ToLowerInvariant(),Does.Not.Contain("key"));
            yield return WalkIsland(hero,point);
            if(Game.Save.keys.Contains(stage))break;
        }
        Assert.That(Game.Save.keys,Does.Contain(stage),site+" reachable by walking");
        Assert.That(Game.UI.Body.Find("Notice panel/Notice").GetComponent<Text>().text,Is.EqualTo("Key Obtained!"));
        var saved=new CampaignStore(directory).Load();
        Assert.That(saved.keys.Count(k=>k==stage),Is.EqualTo(1));
        Assert.That(saved.Site(stage),Is.EqualTo(site));
        Assert.That(Game.UI.Body.Find("Collection counter/Count").GetComponent<Text>().text,Is.EqualTo(saved.keys.Count+"/4"));
        Object.Destroy(Game.gameObject);yield return null;
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        Assert.That(Object.FindObjectsByType<SpriteRenderer>().Any(r=>r.name=="Keys/"+stage),Is.False);
        Assert.That(Game.Save.keys.Count(k=>k==stage),Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator SmokeDoubleExpiresAndTikbalangReturnsToHisStomp()
    {
        Stage("bayan", true);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var boss = Object.FindObjectsByType<EnemyActor>().Single(e => e.Boss);
        var art = boss.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        var doubleFrames = Illustrations.Clip("v_tikbalang/decoy").frames.Select(Illustrations.SpriteFor).ToArray();
        var stompFrames = Illustrations.Clip("v_tikbalang/stomp").frames.Select(Illustrations.SpriteFor).ToArray();
        boss.Damage(12, false);
        Time.timeScale = 2;
        yield return Until(() => doubleFrames.Contains(art.sprite), "Trickster smoke double", 12);
        yield return Until(() => stompFrames.Contains(art.sprite), "Stomp resumes without interrupting the double", 5);
        CaptureStage("Tikbalang");
        yield return null;
    }

    static Transform[] ActiveBolts()
    {
        return Object.FindObjectsByType<SpriteRenderer>().Where(r => r.transform.parent &&
            r.transform.parent.name == "Projectile").Select(r => r.transform.parent).ToArray();
    }

    [UnityTest]
    public IEnumerator SealburstHitsBeforeItSplitsAndShardsUseTheRestOfTheStep()
    {
        Stage("mountain", true);
        yield return SceneManager.LoadSceneAsync("Volcano");
        yield return StageReady("mountain");
        var run = Game.StageUnderTest;
        Game.Pause();
        var seal = Illustrations.Book.patterns.Single(p => p.id == "sealburst");
        var player = run.Juan.Center;
        run.Bolts.Cast(801, seal, player + Vector2.left, player);
        run.Bolts.Tick(seal.split_s + .20f);
        Assert.That(run.Juan.HP, Is.EqualTo(2), "Direct impact applies one hit");
        Assert.That(ActiveBolts(), Is.Empty, "Direct impact cancels the split");

        Vector2 origin = player + Vector2.up * 6;
        const float afterSplit = .18f;
        run.Bolts.Cast(802, seal, origin, origin + Vector2.right);
        run.Bolts.Tick(seal.split_s + afterSplit);
        var children = ActiveBolts();
        Assert.That(children.Length, Is.EqualTo(5));
        Vector2 split = origin + Vector2.right * (seal.speed * Projectiles.MapUnit * seal.split_s);
        foreach (var child in children)
            Assert.That(Vector2.Distance(split, child.position), Is.EqualTo(seal.child_speed * Projectiles.MapUnit * afterSplit).Within(.015f));
        run.Bolts.Clear(802);
        Assert.That(ActiveBolts(), Is.Empty);
    }

    [UnityTest]
    public IEnumerator WardingEyeDriftsWaitsAndSamplesOneNewTarget()
    {
        Stage("mountain", true);
        yield return SceneManager.LoadSceneAsync("Volcano");
        yield return StageReady("mountain");
        var run = Game.StageUnderTest;
        Game.Pause();
        var eye = Illustrations.Book.patterns.Single(p => p.id == "warding_eye");
        Vector2 origin = run.Juan.Center + Vector2.up * 5;
        run.Bolts.Cast(803, eye, origin, origin + Vector2.right);
        var drawing = ActiveBolts().Single();
        run.Bolts.Tick(eye.drift_s);
        Vector2 drift = drawing.position;
        Assert.That(drift.x, Is.GreaterThan(origin.x));
        run.Bolts.Tick(.15f);
        Assert.That(Vector2.Distance(drawing.position, drift), Is.LessThan(.001f));
        run.Juan.Body.position += Vector2.right * 2;
        var locked = (run.Juan.Center - drift).normalized;
        run.Bolts.Tick(eye.lock_s - eye.drift_s - .15f + .10f);
        var expected = drift + locked * (eye.speed * Projectiles.MapUnit * .10f);
        Assert.That(Vector2.Distance(drawing.position, expected), Is.LessThan(.01f));
        run.Juan.Body.position += Vector2.left * 4;
        run.Bolts.Tick(.10f);
        Assert.That(Vector2.Distance(drawing.position, expected + locked * (eye.speed * Projectiles.MapUnit * .10f)),
            Is.LessThan(.01f), "The dart keeps its locked flight direction");
    }

    [UnityTest]
    public IEnumerator ContinuousGroundSupportsJuanAndFocusChangesKeepTheGamePaused()
    {
        Stage("forest", false);
        yield return SceneManager.LoadSceneAsync("HauntedForest");
        yield return StageReady("forest");
        var hero = Object.FindAnyObjectByType<JuanActor>();
        var ground = Object.FindAnyObjectByType<ChronicleScene>().ground;
        hero.Body.position = new Vector2(ground.bounds.center.x,.08f);
        yield return new WaitForFixedUpdate();
        yield return Until(() => hero.Grounded && Mathf.Abs(hero.Foot.y)<.05f, "Land at route height");
        Game.Input.Down("Attack", 44);
        Game.SendMessage("OnApplicationFocus", false);
        Game.SendMessage("OnApplicationPause", true);
        var stopped = hero.Body.position;
        Game.SendMessage("OnApplicationFocus", true);
        Game.SendMessage("OnApplicationPause", false);
        yield return new WaitForSecondsRealtime(.20f);
        Assert.That(Game.Modal && AudioListener.pause && !Game.Input.Fire, Is.True);
        Assert.That(hero.Body.position, Is.EqualTo(stopped));
        Button("Resume").onClick.Invoke();
        yield return Until(() => !Game.Modal && Game.Input.Ready && hero.Grounded,
            "Deliberate resume");
    }

    static IEnumerator WalkIsland(Transform hero, Vector2 uv)
    {
        var target = new Vector2((uv.x - .5f) * 24, (.5f - uv.y) * 12);
        Game.Input.Down("Move", MoveFinger);
        float deadline = Time.realtimeSinceStartup + 4;
        while (Vector2.Distance(hero.position, target) > .10f && Time.realtimeSinceStartup < deadline)
        {
            Game.Input.Drag("Move", MoveFinger, Vector2.ClampMagnitude((target - (Vector2)hero.position) * 3, 1));
            yield return null;
        }
        Game.Input.Up("Move", MoveFinger);
        Assert.That(Vector2.Distance(hero.position, target), Is.LessThan(.13f), "Walk to " + uv);
    }

    static void Interact()
    {
        Assert.That(Game.Input.Down("Interact", 47), Is.True);
        Game.Input.Up("Interact", 47);
    }

    static Text MapObjective() => Game.UI.Body.Find("Objective panel/Objective").GetComponent<Text>();

    static IEnumerator CrossByBanca()
    {
        Interact();
        yield return Until(() => MapObjective().text.StartsWith("Sailing"), "Juan starts the crossing");
        yield return Until(() => !MapObjective().text.StartsWith("Sailing"), "Juan steps onto the other dock");
    }

    [UnityTest]
    public IEnumerator JuanStaysVisibleOnTheBayanShoreAndFruitTreePaths()
    {
        foreach(bool shore in new[]{true,false})
        {
            if(Game){Object.Destroy(Game.gameObject);yield return null;}
            var save=Stage("mountain",false);
            save.attempt="";
            save.returnNode="bayan";
            save.hasMapPosition=true;
            // These points match the old walkable edges shown in the two screenshots.
            Vector2 oldFoot=shore?new Vector2(232,539):new Vector2(125,152);
            save.mapX=(oldFoot.x-600)*.02f;
            save.mapY=(300-oldFoot.y)*.02f;
            Assert.That(new CampaignStore(directory).Save(save),Is.True);
            yield return SceneManager.LoadSceneAsync("Overworld");
            yield return MapWalk();

            var hero=GameObject.Find("Juan on the island").transform;
            var front=GameObject.Find(shore?"Bayan roof":"Fruit tree").GetComponent<SpriteRenderer>();
            var depth=Object.FindAnyObjectByType<IslandDepth>();
            Assert.That(hero.position.y,Is.LessThan(save.mapY-.08f));
            Assert.That(front.enabled,Is.False,"Loading an old position leaves Juan visible");
            foreach(var point in shore?MapPoints(233,551,248,550,262,552,280,552):MapPoints(126,162,139,161,148,166))
            {
                yield return WalkIsland(hero,point);
                Assert.That(depth.BlocksFeet(hero.position),Is.False);
                Assert.That(front.enabled,Is.False,"Foreground scenery leaves the dirt path visible");
            }
        }
    }

    [UnityTest]
    public IEnumerator ForestApproachKeepsJuanOutsideAndVisibleAtTheRoots()
    {
        var save=Stage("mountain",false);
        save.attempt="";
        save.returnNode="forest";
        save.hasMapPosition=true;
        Vector2 oldFoot=new Vector2((386-600)*.02f,(300-382)*.02f);
        save.mapX=oldFoot.x;
        save.mapY=oldFoot.y;
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();

        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        var hero=GameObject.Find("Juan on the island").transform;
        var art=hero.GetComponentInChildren<SpriteRenderer>();
        var depth=scene.GetComponent<IslandDepth>();
        Assert.That(depth.BlocksFeet(oldFoot),Is.True);
        Assert.That(Vector2.Distance(hero.position,oldFoot),Is.GreaterThan(.12f));

        foreach(var point in MapPoints(386,395,400,401,420,405,431,409,445,408))
        {
            yield return WalkIsland(hero,point);
            Assert.That(depth.BlocksFeet(hero.position),Is.False);
            Assert.That(scene.GetComponentsInChildren<SpriteRenderer>().Any(layer =>
                layer.enabled && layer.sortingOrder>art.sortingOrder && layer.bounds.Contains(art.bounds.center)),Is.False);
        }
        yield return Until(()=>MapObjective().text=="Haunted Forest","The forest entrance remains accessible");
    }

    [UnityTest]
    public IEnumerator InteractCarriesJuanOnTheBancaAndKeepsHimVisibleAtTheDock()
    {
        var save=Stage("mountain",false);
        save.attempt="";
        save.returnNode="river";
        save.hasMapPosition=true;
        save.mapX=.26f;
        save.mapY=3.8f;
        Assert.That(new CampaignStore(directory).Save(save),Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return MapWalk();
        Time.timeScale=1;
        var hero=GameObject.Find("Juan on the island").transform;
        var boat=GameObject.Find("Overworld banca").transform;
        var hull=boat.GetComponent<SpriteRenderer>();
        var water=GameObject.Find("Volcano berth water").GetComponent<SpriteRenderer>();
        Assert.That(hull.sprite,Is.SameAs(Illustrations.Flat("Boat/OverworldBanca")));
        Assert.That(water.sprite,Is.SameAs(Illustrations.Flat("Boat/VolcanoBerth"+Game.Save.mapState)));
        Assert.That(water.sortingOrder,Is.LessThan(hull.sortingOrder));
        Assert.That(Quaternion.Angle(boat.rotation,Quaternion.identity),Is.LessThan(.1f));
        var departure=boat.position;
        var departureHeading=boat.right;
        Vector2 savedFoot=new Vector2(Game.Save.mapX,Game.Save.mapY);

        Interact();
        yield return Until(() => Vector3.Distance(boat.position,departure)>.5f,"The banca leaves the mainland dock");
        Assert.That(Vector3.Distance(hero.position,boat.position),Is.LessThan(.01f));
        Assert.That(new Vector2(Game.Save.mapX,Game.Save.mapY),Is.EqualTo(savedFoot));
        yield return Until(()=>boat.position.y<departure.y-2,"The banca turns down the channel");
        Assert.That(boat.right.y,Is.LessThan(-.85f));
        Assert.That(Vector3.Angle(departureHeading,boat.right),Is.GreaterThan(45));
        yield return IslandFrame("Banca sailing down the channel");

        Game.Pause();
        Vector3 paused=boat.position;
        yield return new WaitForSecondsRealtime(.15f);
        Assert.That(boat.position,Is.EqualTo(paused));
        Button("Resume").onClick.Invoke();
        yield return Until(() => !Game.Modal && Game.Input.Ready,"Resume the crossing");
        Time.timeScale=3;
        yield return Until(() => !MapObjective().text.StartsWith("Sailing"),"Disembark at Volcano Island");

        Assert.That(hero.position.x,Is.EqualTo(4.72f).Within(.03f));
        var landed=new CampaignStore(directory).Load();
        Assert.That(new Vector2(landed.mapX,landed.mapY),Is.EqualTo((Vector2)hero.position));
        Assert.That(hero.GetComponentInChildren<SpriteRenderer>().sortingOrder,Is.GreaterThan(hull.sortingOrder));
        Assert.That(Quaternion.Angle(boat.rotation,Quaternion.identity),Is.LessThan(.1f));
        yield return IslandFrame("Moored banca at Volcano Island");

        yield return CrossByBanca();
        Assert.That(hero.position.x,Is.EqualTo(savedFoot.x).Within(.03f));
        Assert.That(boat.position,Is.EqualTo(departure));
        Assert.That(Quaternion.Angle(boat.rotation,Quaternion.identity),Is.LessThan(.1f));
    }

    static IEnumerator CheckMapPrompt(string action, string expectedGoal)
    {
        var caption = Game.UI.Body.Find("Actions/Interact/Caption").GetComponent<Text>();
        var goal = Game.UI.Body.Find("Objective panel/Objective").GetComponent<Text>();
        yield return Until(() => caption.isActiveAndEnabled && caption.text == action, action + " prompt");
        var scene = Object.FindAnyObjectByType<ChronicleScene>();
        var goalCorners = new Vector3[4];
        var controlCorners = new Vector3[4];
        var original = new Vector2Int(Screen.width, Screen.height);
        var mode = Screen.fullScreenMode;
        bool resize = Application.platform == RuntimePlatform.WindowsPlayer;
        var sizes = resize ? new[] { new Vector2Int(960,540), new Vector2Int(1080,540),
            new Vector2Int(1170,540), new Vector2Int(1200,540) } : new[] { original };
        try
        {
            foreach (var size in sizes)
            {
                if (resize)
                {
                    Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
                    yield return Until(() => Screen.width == size.x && Screen.height == size.y, "Map at " + size);
                }
                yield return null;
                yield return new WaitForEndOfFrame();
                AssertExplorationView(scene);
                Assert.That(goal.text, Does.StartWith(expectedGoal));
                Assert.That(goal.preferredHeight, Is.LessThanOrEqualTo(goal.rectTransform.rect.height + 1));
                Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 1));
                goal.rectTransform.GetWorldCorners(goalCorners);
                ((RectTransform)caption.transform.parent).GetWorldCorners(controlCorners);
                Assert.That(goalCorners[0].y, Is.GreaterThan(controlCorners[1].y));
                caption.rectTransform.GetWorldCorners(controlCorners);
                Assert.That(controlCorners[0].y, Is.GreaterThanOrEqualTo(Screen.safeArea.yMin - 1));
                TestContext.Out.WriteLine($"{action} at {Screen.width}x{Screen.height}: covered exploration view and readable prompt");
                if (!resize) SaveFrame("World Map - " + action);
            }
        }
        finally
        {
            if (resize) Screen.SetResolution(original.x, original.y, mode);
        }
    }

    static void AssertExplorationView(ChronicleScene island)
    {
        var lower = island.view.WorldToScreenPoint(island.mapPlate.bounds.min);
        var upper = island.view.WorldToScreenPoint(island.mapPlate.bounds.max);
        Assert.That(lower.x,Is.LessThanOrEqualTo(1));
        Assert.That(lower.y,Is.LessThanOrEqualTo(1));
        Assert.That(upper.x,Is.GreaterThanOrEqualTo(Screen.width-1));
        Assert.That(upper.y,Is.GreaterThanOrEqualTo(Screen.height-1));
        Assert.That(upper.y-lower.y,Is.GreaterThan(Screen.height*2));
        var foot=island.view.WorldToViewportPoint(GameObject.Find("Juan on the island").transform.position);
        Assert.That(foot.x,Is.InRange(0f,1f));Assert.That(foot.y,Is.InRange(0f,1f));
    }

    [UnityTest]
    public IEnumerator NewCampaignWalksToTheWarningAndEntersTheEveningBayan()
    {
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(() => Game && !Game.Busy && SceneManager.GetActiveScene().name == "MainMenu", "Menu");
        Button("Play").onClick.Invoke();
        Button("New game").onClick.Invoke();
        yield return Until(() => Game.Input.Context == Context.Comic && Game.Input.Ready, "Prologue");
        AssertComicPanel("prologue",0);
        TurnComicPanel();
        yield return Until(()=>Game.Input.Ready,"Release comic panel");
        AssertComicPanel("prologue",1);
        yield return HoldComic();
        yield return Until(() => Game.Input.Context == Context.Map && Game.Input.Ready, "Dusk");
        Time.timeScale = 2;
        var hero = GameObject.Find("Juan on the island").transform;
        var island=Object.FindAnyObjectByType<ChronicleScene>();
        yield return null;
        AssertExplorationView(island);
        Assert.That(Game.UI.IsUnderTouchPad(island.view.WorldToScreenPoint(hero.position)), Is.False,
            "Juan is clear of the default movement stick at the bayan entrance");
        var origin=island.view.transform.position;
        foreach (var waypoint in ErrandPath) yield return WalkIsland(hero, waypoint);
        Assert.That(Vector2.Distance(origin,island.view.transform.position),Is.GreaterThan(3));
        yield return CheckMapPrompt("Inspect", "Gather food");
        Interact();
        yield return Until(() => Game.Input.Context == Context.Comic && Game.Input.Ready, "Medallion comic");
        AssertComicPanel("medallion",0);
        yield return HoldComic();
        yield return Until(() => Game.Input.Context == Context.Map && Game.Input.Ready, "Evening");
        Assert.That(Game.Save.medallion && Game.Save.mapState == 1, Is.True);
        hero = GameObject.Find("Juan on the island").transform;
        Time.timeScale = 2;
        foreach (var waypoint in ErrandPath.Reverse()) yield return WalkIsland(hero, waypoint);
        yield return CheckMapPrompt("Enter", "Burning Bayan");
        Interact();
        yield return Until(() => Game.Modal && Game.Input.Context == Context.Menu, "Bayan loadout");
        Button("Enter stage").onClick.Invoke();
        yield return Until(()=>!Game.Busy && Game.StageUnderTest!=null && Game.Save.attempt=="bayan","First stage initialized");
        Assert.That(Game.Save.equipped, Is.EqualTo("shield"));
    }
}
