using System.Collections;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public partial class CampaignPlayTests
{
    // Drive the same actions as the touch pads. Physics, damage, encounter timers and saves run normally.
    sealed class RouteControls
    {
        const int Stick = 51, Fire = 52, Jump = 53, Dodge = 54, Special = 55;
        readonly StageRun stage;
        readonly JuanActor juan;
        readonly ChronicleInput input;
        readonly float boardingX;
        float dodgeAgain, jumpAgain;

        public RouteControls(StageRun stage)
        {
            this.stage = stage;
            juan = stage.Juan;
            input = stage.Input;
            boardingX = juan.Foot.x;
        }

        void Tap(string action, int finger)
        {
            if (input.Down(action, finger)) input.Up(action, finger);
        }

        EnemyActor Target()
        {
            EnemyActor chosen = null;
            float distance = float.MaxValue;
            foreach (var enemy in stage.EnemiesUnderTest)
            {
                if (!enemy.Targetable) continue;
                float d = Vector2.Distance(enemy.Center, juan.Center);
                if (!enemy.Boss && stage.Game.Save.checkpoint=="boss") d *= .48f;
                if (d < distance) { distance = d; chosen = enemy; }
            }
            return chosen;
        }

        void Aim(EnemyActor target, float move)
        {
            input.Down("Attack", Fire);
            Vector2 direction = Vector2.right;
            if (target)
            {
                // Use the fingertip of the nearest shooting pose, including the low dodge pose.
                var point = target.Center;
                direction = point - juan.Center;
                string pose = !juan.Grounded ? "shoot_jump" : Mathf.Abs(move) > .65f ? "shoot_run" : "shoot_stand";
                var release = Illustrations.Clip(Illustrations.Key("juan", pose, Illustrations.Direction(direction))).frames[2];
                direction = point - (juan.Foot + new Vector2(release.sx, release.sy));
            }
            input.Drag("Attack", Fire, direction.normalized);
        }

        bool Incoming()
        {
            foreach (var bolt in stage.Bolts.BoltsUnderTest)
            {
                if (!bolt.live || bolt.player) continue;
                var relative = bolt.v - juan.Body.linearVelocity;
                float t = Mathf.Clamp(Vector2.Dot(juan.Center - bolt.p, relative) /
                    Mathf.Max(relative.sqrMagnitude, .01f), 0, .20f);
                Vector2 at = bolt.p + bolt.v * t;
                if (Vector2.Distance(at, juan.Hurtbox.ClosestPoint(at - juan.Body.linearVelocity*t) +
                    juan.Body.linearVelocity*t) < bolt.radius + .12f) return true;
            }
            return false;
        }

        bool JumpForRoute()
        {
            float x = juan.Foot.x, y = juan.Foot.y;
            foreach (var h in stage.Config.hazards)
                if (h.kind!="ward" && y<h.top && h.x-x<1.7f && h.x>x-.3f) return true;
            return false;
        }

        public void Step(bool traverse, bool jumpToAvoid = true)
        {
            var target = Target();
            bool river = stage.Index == 2;
            bool arena = stage.Game.Save.checkpoint == "boss";
            float move = traverse && !river && !arena ? 1 : 0;
            if (river) move = Mathf.Clamp((boardingX - juan.Foot.x) * 2, -1, 1);
            if (arena && !river && target)
            {
                // Keep space for the warnings and stay inside the camera's arena.
                float station = stage.Index == 3 ? stage.Left + .75f :
                    target.Foot.x > stage.ArenaCenter ? stage.Left + 2.1f : stage.Right - 2.1f;
                move = Mathf.Clamp((station - juan.Foot.x) * 2, -1, 1);
            }
            bool threat = Incoming();
            bool jump = traverse && !river && !arena && JumpForRoute();
            if (arena && stage.Index==3)
            {
                foreach (Transform actor in stage.Root)
                {
                    if (!actor.gameObject.activeSelf || actor.name!="m_fx/ward" || actor.position.x<stage.Left) continue;
                    // Hold the safe side of the seal for the entire tell, including its armed frame.
                    float refuge = actor.position.x < stage.Left+4.4f ? actor.position.x+2.7f : stage.Left+1.8f;
                    move=Mathf.Clamp((refuge-juan.Foot.x)*2,-1,1);
                    break;
                }
                if (target && !target.Boss && Vector2.Distance(juan.Center,target.Center)<2.0f) threat=true;
            }
            if (jumpToAvoid && (arena || river) && threat) jump = true;
            if (threat && !juan.Shielded && Time.time >= dodgeAgain && arena && !river)
            {
                if (stage.Index==3) move = juan.Foot.x < stage.Left+2.9f ? 1 : -1;
                else if (juan.Foot.x < stage.Left + 3) move = 1;
                else if (juan.Foot.x > stage.Right - 3) move = -1;
                Tap("Dodge", Dodge);
                dodgeAgain = Time.time + .78f;
            }
            input.Down("Move", Stick);
            input.Drag("Move", Stick, new Vector2(move, 0));
            Aim(target, move);
            if (target && !juan.Shielded && juan.Recharge <= 0) Tap("Special", Special);
            if (jump && juan.Grounded && Time.time >= jumpAgain)
            {
                input.Down("Jump", Jump);
                jumpAgain = Time.time + .24f;
            }
            if (juan.Body.linearVelocity.y <= 0 && Time.time >= jumpAgain) input.Up("Jump", Jump);
        }

        public void Release()
        {
            input.Up("Attack", Fire); input.Up("Move", Stick); input.Up("Jump", Jump);
        }
    }

    static readonly string[] RouteStages = { "bayan", "forest", "river", "mountain" };

    [UnityTest]
    public IEnumerator RouteAndBossCanBeClearedWithPlayerControls([ValueSource(nameof(RouteStages))] string stage)
    {
        var campaign = Stage(stage, false);
        Assert.That(new CampaignStore(directory).Save(campaign), Is.True);
        yield return SceneManager.LoadSceneAsync(SceneNames[Campaign.Index(stage)]);
        yield return StageReady(stage);
        var game = Game;
        yield return PlayThroughStage(game,stage);
    }

    static IEnumerator PlayThroughStage(ChronicleGame game,string stage)
    {
        ReviewCapture.Chapter(Campaign.Names[Campaign.Index(stage)]);
        bool opensStory=!game.Save.clears.Contains(stage) || stage=="mountain";
        float limit=Time.realtimeSinceStartup+170;
        StageRun run=null;
        RouteControls driver=null;
        int retries=0, hp=0;
        float bestX=0, lastAdvance=0;
        var fixedStep=new WaitForFixedUpdate();
        var reader=game.StartCoroutine(ReadWhileFighting(game,stage));
        while(game.Save.attempt==stage && Time.realtimeSinceStartup<limit)
        {
            if(game.Busy || game.Input.Context!=Context.Stage || !game.Input.Ready || game.Modal)
            {
                if(game.Modal && !game.Busy && game.StageUnderTest!=null && game.StageUnderTest.Juan.Dead)
                {
                    if(++retries>3)break;
                    Button("Retry").onClick.Invoke();
                }
                yield return null;
                continue;
            }
            if(run!=game.StageUnderTest)
            {
                run=game.StageUnderTest;
                driver=new RouteControls(run);
                bestX=run.Juan.Foot.x;lastAdvance=Time.time;hp=run.Juan.HP;
            }
            Time.timeScale=3;
            if(run.Juan.Dead){yield return null;continue;}
            driver.Step(true);
            float x=run.Juan.Foot.x;
            if(hp!=run.Juan.HP)
            {
                hp=run.Juan.HP;
                var boss=run.EnemiesUnderTest.FirstOrDefault(e=>e.Boss);
                TestContext.Out.WriteLine($"{stage} at {run.Juan.Foot}, HP {hp}, checkpoint {game.Save.checkpoint}, {boss?.Bar}.");
            }
            if(x>bestX+.4f){bestX=x;lastAdvance=Time.time;}
            if(!run.Juan.Dead && run.Index!=2 && game.Save.checkpoint!="boss" && Time.time-lastAdvance>8)break;
            yield return fixedStep;
        }
        game.StopCoroutine(reader);
        driver?.Release();
        if (game.Save.attempt==stage || !game.Save.clears.Contains(stage))
            Assert.Fail($"{stage} at {run?.Juan?.Foot}, checkpoint {game.Save.checkpoint}, retries {retries}, " +
                (run==null?"No active encounter":string.Join(", ",run.EnemiesUnderTest.Where(e => e).Select(e => e.Kind+" "+e.HP)))+
                "\n"+CurrentScreen());
        Button("Continue").onClick.Invoke();
        yield return Until(() => !game.Busy && game.Input.Context == (opensStory?Context.Comic:Context.Map) && game.Input.Ready,
            "The completed stage returns to its campaign destination");
    }

    static IEnumerator ReadWhileFighting(ChronicleGame game,string stage)
    {
        while(game.Save.attempt==stage)
        {
            if(!game.Busy && game.Input.Ready && game.Input.Context==Context.Comic)
            {
                if(game.Modal)Button("Next").onClick.Invoke();
                else if(game.Save.pendingStory=="reveal")yield return ReadComic("reveal");
            }
            yield return null;
        }
    }

    static IEnumerator MapWalk(params Vector2[] route)
    {
        yield return Until(()=>Game && !Game.Busy && Game.Input.Context==Context.Map && Game.Input.Ready,"Island ready");
        Time.timeScale=3;
        var hero=GameObject.Find("Juan on the island").transform;
        foreach(var point in route)yield return WalkIsland(hero,point);
    }

    static IEnumerator ReadComic(string id)
    {
        yield return Until(()=>!Game.Busy && Game.Input.Ready && Game.Input.Context==Context.Comic &&
            !Game.Modal && Game.Save.pendingStory==id,"Open "+id);
        if (ReviewCapture.Active)
        {
            ReviewCapture.Chapter(id switch
            {
                "prologue" => "Prologue",
                "medallion" => "Juan finds the Anting-Anting",
                "home" => "What happened to Pedro",
                "captives" => "The forest captives",
                "pedro" => "Pedro is rescued",
                "family" => "Before the mountain",
                "reveal" => "The final confrontation",
                "good" => "Good ending",
                "bad" => "Bad ending",
                _ => id
            });
            int panels = Illustrations.Book.stories.Single(story => story.id == id).panels;
            for (int i = Game.Save.storyPanel; i < panels; i++)
            {
                yield return new WaitForSecondsRealtime(.91f);
                yield return Until(() => !Game.Busy && Game.Input.Ready, "Comic panel ready");
                TurnComicPanel();
            }
        }
        else yield return HoldComic();
        yield return Until(()=>Game.Save.stories.Contains(id),"Completed "+id);
    }

    static IEnumerator EnterFromMap(string id)
    {
        Interact();
        yield return Until(()=>Game.Modal && !Game.Busy && Game.Input.Context==Context.Menu,id+" loadout");
        Button("Enter stage").onClick.Invoke();
        yield return StageReady(id);
    }

    IEnumerator ReadEndingPanels(string id,int firstPanel=0)
    {
        yield return Until(()=>!Game.Busy && Game.Input.Context==Context.Comic && Game.Input.Ready &&
            Game.Save.pendingEnding==id,"Selected ending "+id);
        var story=Illustrations.Book.stories.Single(s=>s.id==id);
        ReviewCapture.Chapter(id == "good" ? "Good ending" : "Bad ending");
        Assert.That(Game.Save.storyPanel,Is.EqualTo(firstPanel));
        for(int i=firstPanel;i<story.panels;i++)
        {
            yield return null;
            AssertComicPanel(id,i);
            if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(.85f);
            int next=i+1;
            TurnComicPanel();
            yield return Until(()=>!Game.Busy && Game.Input.Ready &&
                (next<story.panels?Game.Save.storyPanel==next:SceneManager.GetActiveScene().name=="Results"),
                $"Commit {id} ending panel {i+1}");
        }
        Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("Results"));
        Assert.That(new CampaignStore(directory).Load().endings,Does.Contain(id));
    }

    [UnityTest, Timeout(480000)]
    public IEnumerator MissedRiverKeyCanChangeTheEndingAfterTheBadComic()
    {
        // Enter the first finale with three keys. All subsequent saves come from the normal game.
        var saved=Stage("mountain",true);
        saved.keys.AddRange(new[]{"bayan","forest","mountain"});
        saved.sites.Single(s=>s.stage=="river").site="river-1";
        Assert.That(new CampaignStore(directory).Save(saved),Is.True);
        yield return SceneManager.LoadSceneAsync("Volcano");
        yield return StageReady("mountain");
        using var capture = ReviewCapture.Begin("alternate");
        yield return PlayThroughStage(Game,"mountain");
        Assert.That(Game.Save.pendingEnding,Is.EqualTo("bad"));
        if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(1.15f);
        TurnComicPanel();
        yield return Until(()=>Game && Game.Input.Ready,"Second bad-ending panel");
        var host=Game;
        host.SendMessage("OnApplicationPause",true);
        Object.Destroy(host.gameObject);
        yield return null;
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Restart campaign process state");
        Button("Play").onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return ReadEndingPanels("bad",1);
        if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(1.65f);
        Button("Return to the island").onClick.Invoke();
        var islandPath=VolcanoPath;
        yield return MapWalk(islandPath.Reverse().ToArray());
        yield return CrossByBanca();
        yield return MapWalk(new Vector2(.510f,.205f));
        yield return MapWalk(MapPoints(613,123,612,112,602,106));
        Assert.That(Game.Save.keys,Does.Contain("river"));
        var recovered=new CampaignStore(directory).Load();
        Assert.That(recovered.keys.Distinct().Count(),Is.EqualTo(4));
        Assert.That(recovered.Site("river"),Is.EqualTo(saved.Site("river")));
        Assert.That(recovered.mapState,Is.EqualTo(5));
        yield return MapWalk(MapPoints(612,112));
        yield return MapWalk(new Vector2(.510f,.176f));
        yield return CrossByBanca();
        yield return MapWalk(islandPath);
        yield return EnterFromMap("mountain");
        yield return PlayThroughStage(Game,"mountain");
        yield return ReadEndingPanels("good");
        if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(1.65f);
        var both=new CampaignStore(directory).Load();
        Assert.That(both.endings,Is.EquivalentTo(new[]{"bad","good"}));
        Assert.That(both.clears,Is.EquivalentTo(Campaign.Stages));
        Assert.That(both.stories.Count(s=>s=="pedro"),Is.EqualTo(1));
    }

    [UnityTest, Timeout(720000)]
    public IEnumerator NewCampaignReachesTheEndingThroughAllFourIslandEntrances()
    {
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Fresh menu");
        using var capture = ReviewCapture.Begin("campaign");
        ReviewCapture.Chapter("Main menu to the final ending");
        if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(1.4f);
        Button("Play").onClick.Invoke();
        if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(.8f);
        Button("New game").onClick.Invoke();
        yield return ReadComic("prologue");
        yield return MapWalk();CaptureStage("Dusk");yield return null;
        yield return MapWalk(ErrandPath);
        Interact();
        yield return ReadComic("medallion");
        yield return MapWalk(ErrandPath.Reverse().ToArray());
        var game=Game;
        foreach(string stage in RouteStages)
        {
            if(stage=="forest")
            {
                yield return MapWalk(ErrandPath);
                yield return MapWalk(ForestPath);
            }
            if(stage=="river")
                yield return MapWalk(RiverPath);
            if(stage=="mountain")
            {
                yield return MapWalk(new Vector2(.510f,.176f));
                yield return CrossByBanca();
                yield return MapWalk(VolcanoPath);
            }
            Interact();
            yield return Until(()=>game.Modal && game.Input.Context==Context.Menu && !game.Busy,stage+" loadout");
            Button("Enter stage").onClick.Invoke();
            yield return PlayThroughStage(game,stage);
            Assert.That(new CampaignStore(directory).Load().clears,Does.Contain(stage));
            if(stage=="bayan")yield return ReadComic("home");
            if(stage=="forest")yield return ReadComic("captives");
            if(stage=="river"){yield return ReadComic("pedro");yield return ReadComic("family");}
        }
        Assert.That(game.Save.keys.Count,Is.LessThan(4),"Following the stage entrances alone leaves optional keys to discover");
        string selected=game.Save.keys.Count==4?"good":"bad";
        Assert.That(game.Save.pendingEnding,Is.EqualTo(selected));
        Assert.That(game.Save.heard,Does.Contain("river-intro"));
        Assert.That(game.Save.heard,Does.Contain("mountain-challenge"));
        game.SendMessage("OnApplicationPause",true);game.SendMessage("OnApplicationPause",false);
        ConfirmMainMenu();
        yield return Until(()=>!game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Return with ending pending");
        Button("Play").onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return ReadComic(selected);
        yield return Until(()=>!game.Busy && SceneManager.GetActiveScene().name=="Results","Ending results");
        CaptureStage("Ending result");
        if (ReviewCapture.Active) yield return new WaitForSecondsRealtime(1.65f);
        Button("Credits").onClick.Invoke();Button("Back").onClick.Invoke();
        Button("Return to the island").onClick.Invoke();
        yield return MapWalk();
        CaptureStage("Morning");yield return null;
        Assert.That(game.Save.mapState,Is.EqualTo(5));
        Assert.That(game.Save.endings,Does.Contain(selected));
        Assert.That(game.Save.stories,Does.Contain("reveal"));
    }
}
