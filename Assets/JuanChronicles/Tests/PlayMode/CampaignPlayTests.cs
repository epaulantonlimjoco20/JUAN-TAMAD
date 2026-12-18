using System;
using System.Collections;
using System.IO;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;

public partial class CampaignPlayTests
{
    string directory;
    Touchscreen touch;
    const string TouchLayout="JuanCampaignTestTouch";
    bool previousBackground;
    InputSettings priorInputSettings, simulatedInputSettings;
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        previousBackground=Application.runInBackground;
        Application.runInBackground=true;
        var previous=Object.FindAnyObjectByType<ChronicleGame>();
        if(previous)Object.Destroy(previous.gameObject);
        yield return null;
        directory=Path.Combine(Application.temporaryCachePath,"JuanPlayTest-"+Guid.NewGuid().ToString("N"));
        ChronicleGame.TestSaveDirectory=directory;
    }
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if(touch!=null)
        {
            if(touch.added)InputSystem.RemoveDevice(touch);
            InputSystem.RemoveLayout(TouchLayout);
        }
        touch=null;
        if (simulatedInputSettings)
        {
            InputSystem.settings = priorInputSettings;
            Object.Destroy(simulatedInputSettings);
            simulatedInputSettings = null;
        }
        var host=Object.FindAnyObjectByType<ChronicleGame>();
        if(host && host.Busy)yield return Until(()=>!host || !host.Busy,"Finish scene activation before disposing the isolated campaign");
        if(host)Object.Destroy(host.gameObject);
        yield return null;
        ChronicleGame.TestSaveDirectory=null;
        if(Directory.Exists(directory))Directory.Delete(directory,true);
        Time.timeScale=1;
        Application.runInBackground=previousBackground;
    }
    static IEnumerator Until(Func<bool> test,string name,float seconds=10)
    {
        float limit=Time.realtimeSinceStartup+seconds;
        while(!test() && Time.realtimeSinceStartup<limit)yield return null;
        if(!test())Assert.Fail(name+"\n"+CurrentScreen());
    }
    static string CurrentScreen()
    {
        var game=Game;
        var hero=game?.StageUnderTest?.Juan;
        return $"{SceneManager.GetActiveScene().name}, focused={Application.isFocused}, " +
            $"modal={game?.Modal}, context={game?.Input.Context}, ready={game?.Input.Ready}, " +
            $"scale={Time.timeScale}, move={game?.Input.Move}, fire={game?.Input.Fire}, jump={game?.Input.JumpHeld}, " +
            $"foot={hero?.Foot}, HP={hero?.HP}, seed={game?.Save?.seed}, size={Screen.width}x{Screen.height}, " +
            "buttons=["+string.Join(", ",Object.FindObjectsByType<Button>().Select(b=>b.name))+"]";
    }
    static Button Button(string label)
    {
        var button=Object.FindObjectsByType<Button>().FirstOrDefault(b=>b.name==label);
        if(!button)Assert.Fail("Missing button "+label+"\n"+CurrentScreen());
        ReviewCapture.Mark(button.GetComponent<RectTransform>(), label);
        return button;
    }
    static ChronicleGame Game=>Object.FindAnyObjectByType<ChronicleGame>();
    static RectTransform ComicFrame() => (RectTransform)Game.UI.Body.Find("Comic frame");

    static void AssertComicPanel(string id,int index)
    {
        var frame=ComicFrame();
        var panels=frame.GetComponentsInChildren<RawImage>(true);
        Assert.That(panels,Has.Length.EqualTo(1));
        var image=panels[0];
        Assert.That(image.isActiveAndEnabled,Is.True);
        Assert.That(image.texture,Is.SameAs(Illustrations.Texture("Comics/"+id+index/6)));
        Assert.That(image.uvRect.x,Is.EqualTo((index%3)/3f).Within(.0001f));
        Assert.That(image.uvRect.y,Is.EqualTo(index%6<3?.5f:0f).Within(.0001f));
        Assert.That(image.rectTransform.anchoredPosition,Is.EqualTo(Vector2.zero));
        Assert.That(image.rectTransform.rect.width,Is.LessThanOrEqualTo(frame.rect.width));
        Assert.That(image.rectTransform.rect.height,Is.LessThanOrEqualTo(frame.rect.height));
    }

    static Vector2 ComicSide(int direction) => new Vector2(Screen.width*(direction<0?.23f:.77f),Screen.height*.5f);

    static void TurnComicPanel(int direction=1)
    {
        var frame=ComicFrame();
        ReviewCapture.Mark((RectTransform)frame.Find("Illustration"), "Comic panel");
        var point = ComicSide(direction);
        var pointer = new PointerEventData(EventSystem.current) { position = point, pressPosition = point };
        var viewport = frame.gameObject;
        ExecuteEvents.Execute(viewport, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(viewport, pointer, ExecuteEvents.pointerUpHandler);
    }

    static IEnumerator HoldComic()
    {
        var viewport = Game.UI.Body.Find("Comic frame").gameObject;
        var point = ComicSide(1);
        var pointer = new PointerEventData(EventSystem.current) { position = point, pressPosition = point };
        ExecuteEvents.Execute(viewport, pointer, ExecuteEvents.pointerDownHandler);
        yield return new WaitForSecondsRealtime(1.1f);
        if(viewport)ExecuteEvents.Execute(viewport, pointer, ExecuteEvents.pointerUpHandler);
    }
    static void ConfirmMainMenu()
    {
        Button("Main menu").onClick.Invoke();
        Button("Main menu").onClick.Invoke();
    }
    Campaign Stage(string id,bool boss)
    {
        var c=Campaign.New(101,null);c.FinishStory("prologue");c.pendingStory="medallion";c.FinishStory("medallion");
        foreach(string previous in Campaign.Stages.Take(Campaign.Index(id)))
        {
            c.Begin(previous,"shield");c.Win(previous);while(c.pendingStory!="")c.FinishStory(c.pendingStory);
        }
        if(id=="mountain"){c.pendingStory="reveal";c.FinishStory("reveal");}
        // Combat fixtures resume after the stage's exchanges. Story traversal tests use unread dialogue.
        var lines=JsonUtility.FromJson<DialogueBook>(Resources.Load<TextAsset>("Chronicles/Dialogue").text);
        foreach(var exchange in lines.exchanges.Where(e=>e.id.StartsWith(id+"-")))c.heard.Add(exchange.id);
        c.Begin(id,"shield");c.checkpoint=boss?"boss":"start";
        Assert.That(new CampaignStore(directory).Save(c),Is.True);return c;
    }
    [UnityTest]
    public IEnumerator NewGamePlaysThePrologueAndSkipCommitsDusk()
    {
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>SceneManager.GetActiveScene().name=="MainMenu" && Game && Game.UI.Body.childCount>0,"Main menu");
        var title = Game.UI.Body.Find("Landscape layout/Juan Tamad title").GetComponentsInChildren<Text>();
        CollectionAssert.AreEqual(new[] { "Juan", "Tamad", "The Anting-Anting Chronicles" }, title.Select(label => label.text));
        CollectionAssert.AreEqual(new[] { "DynaPuff-SemiBold", "DynaPuff-SemiBold", "Carlito-Bold" }, title.Select(label => label.font.name));
        foreach (var label in title)
        {
            Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width), label.text);
            Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height), label.text);
        }
        Button("Play").onClick.Invoke();
        Assert.That(Object.FindObjectsByType<Button>().Any(button => button.name == "Continue"), Is.False);
        AddTestTouchscreen();
        Canvas.ForceUpdateCanvases();
        var newGame=RectTransformUtility.WorldToScreenPoint(null,Button("New game").transform.position);
        Finger(1,TouchPhase.Began,newGame);
        yield return null;yield return null;
        Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("MainMenu"));
        Finger(1,TouchPhase.Ended,newGame);
        yield return Until(()=>Game && Game.Input.Context==Context.Comic && Game.Input.Ready,"Illustrated prologue");
        Assert.That(Game.Save.pendingStory,Is.EqualTo("prologue"));
        Assert.That(Game.UI.Body.GetComponentsInChildren<Button>(true), Is.Empty);
        Assert.That(Game.UI.Body.GetComponentsInChildren<Text>(true), Is.Empty);
        AssertComicPanel("prologue",0);
        TurnComicPanel(-1);
        Assert.That(Game.Save.storyPanel,Is.Zero);
        Canvas.ForceUpdateCanvases();
        var right=ComicSide(1);
        var left=ComicSide(-1);
        Finger(2,TouchPhase.Began,right);
        yield return null;yield return null;
        Finger(2,TouchPhase.Ended,right);
        yield return Until(()=>Game.Save.storyPanel==1,"A tap advances one panel");
        yield return null;yield return null;
        AssertComicPanel("prologue",1);
        Assert.That(Game.UI.Body.GetComponentsInChildren<Button>(true), Is.Empty);
        CaptureStage("UI-Comic-Panel");
        yield return Until(()=>Game.Input.Ready,"Release right tap");
        Finger(3,TouchPhase.Began,left);
        yield return null;yield return null;
        Finger(3,TouchPhase.Ended,left);
        yield return Until(()=>Game.Save.storyPanel==0 && Game.Input.Ready,"Left tap returns to the first panel");
        AssertComicPanel("prologue",0);
        Finger(4,TouchPhase.Began,right);
        yield return null;yield return null;
        Finger(4,TouchPhase.Canceled,right);
        yield return null;yield return null;
        Assert.That(Game.Save.storyPanel,Is.Zero,"A canceled touch must not turn the panel");
        Finger(5,TouchPhase.Began,left);
        yield return new WaitForSecondsRealtime(.45f);
        Assert.That(Game.Save.storyPanel,Is.Zero,"A partial hold leaves the panel in place");
        Assert.That(Game.UI.Body.GetComponentsInChildren<Button>(true),Is.Empty);
        yield return Until(()=>Game.Busy || Game.Input.Context!=Context.Comic,"Holding skips without a confirmation");
        Finger(5,TouchPhase.Ended,left);
        yield return Until(()=>Game.Input.Context==Context.Map && !Game.Busy,"Dusk exploration");
        Assert.That(Game.Save.stories,Does.Contain("prologue"));Assert.That(Game.Save.medallion,Is.False);
        Assert.That(Object.FindObjectsByType<EventSystem>().Length,Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<AudioListener>().Length,Is.EqualTo(1));
    }
    void Finger(int id,TouchPhase phase,Vector2 p)
    {
        InputSystem.QueueStateEvent(touch,new TouchState{touchId=id,phase=phase,position=p});
    }

    [UnityTest]
    public IEnumerator ControlCustomizationPreviewsAndPersistsOnlyAppliedValues()
    {
        var saved = Stage("river", false);
        saved.equipped = "piercing";
        Assert.That(new CampaignStore(directory).Save(saved), Is.True);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(() => Game && !Game.Busy && SceneManager.GetActiveScene().name == "MainMenu", "Main menu");
        yield return new WaitForSecondsRealtime(.28f);
        CaptureStage("UI-MainMenu");
        yield return null;
        Button("Settings").onClick.Invoke();
        CaptureStage("UI-Settings");
        yield return null;
        Button("Controls").onClick.Invoke();
        Button("Customize").onClick.Invoke();

        Slider FindSlider(string name) => Game.UI.Body.GetComponentsInChildren<Slider>().Single(item => item.name == name);
        void SelectPad(string name) => Game.UI.Body.GetComponentsInChildren<ControlPositionDrag>()
            .Single(control => control.ActionName == name).OnPointerDown(new PointerEventData(EventSystem.current));
        SelectPad("Attack");
        FindSlider("Button size").value = Preferences.MaxControlSize;
        FindSlider("Button opacity").value = Preferences.MinControlOpacity;
        var preview = Game.UI.Body.GetComponentsInChildren<ControlPositionDrag>()
            .Single(control => control.ActionName == "Attack").GetComponent<CanvasGroup>();
        Assert.That(preview.alpha, Is.EqualTo(Preferences.MinControlOpacity));
        Assert.That(preview.transform.localScale.x, Is.GreaterThan(.58f));
        CaptureStage("UI-Customize");
        yield return null;
        Button("Back").onClick.Invoke();
        Assert.That(Game.Prefs.placement.Read("Attack").Scale, Is.EqualTo(Preferences.DefaultControlSize));
        Assert.That(Game.Prefs.placement.Read("Attack").Opacity, Is.EqualTo(Preferences.DefaultControlOpacity));

        Button("Controls").onClick.Invoke();
        Button("Customize").onClick.Invoke();
        Button("Left-handed").onClick.Invoke();
        Assert.That(Game.UI.Body.GetComponentsInChildren<ControlPositionDrag>()
            .Single(control => control.ActionName == "Move").GetComponent<RectTransform>().anchorMin.x, Is.GreaterThan(.5f));
        Button("Reset defaults").onClick.Invoke();
        SelectPad("Attack");
        Assert.That(FindSlider("Button size").value, Is.EqualTo(Preferences.DefaultControlSize));
        FindSlider("Button size").value = Preferences.MaxControlSize;
        FindSlider("Button opacity").value = Preferences.MinControlOpacity;
        Button("Apply").onClick.Invoke();
        var restored = new CampaignStore(directory).Load().settings.placement;
        Assert.That(restored.Read("Attack").Scale, Is.EqualTo(Preferences.MaxControlSize));
        Assert.That(restored.Read("Attack").Opacity, Is.EqualTo(Preferences.MinControlOpacity));
        Assert.That(restored.Read("Dodge").Scale, Is.EqualTo(Preferences.DefaultControlSize));

        Button("Back").onClick.Invoke();
        Button("Play").onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return StageReady("river");
        var actions = Game.UI.Body.Find("Actions");
        Assert.That(actions.Find("Attack").localScale.x, Is.EqualTo(Preferences.MaxControlSize*Game.UI.Body.rect.height/720f).Within(.001f));
        Assert.That(actions.Find("Attack").GetComponent<CanvasGroup>().alpha, Is.EqualTo(Preferences.MinControlOpacity));
        Assert.That(Game.Save.equipped,Is.EqualTo("piercing"));
        Assert.That(actions.Find("Special/Face").GetComponent<Image>().sprite.texture.name,Is.EqualTo(Game.Save.equipped));
        CaptureStage("UI-RiverHUD");
        yield return null;
        Assert.That(Game.UI.Body.Find("Collection counter"),Is.Null);
        Assert.That(Game.UI.Body.Find("Special status"),Is.Null);
    }

    void AddTestTouchscreen()
    {
        // The synthetic fingers exercise the same EventSystem handlers even when another desktop window has focus.
        priorInputSettings = InputSystem.settings;
        simulatedInputSettings = Object.Instantiate(priorInputSettings);
        simulatedInputSettings.hideFlags = HideFlags.HideAndDontSave;
        simulatedInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        simulatedInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        if (!Application.isFocused && Game) Game.SendMessage("OnApplicationFocus", true);
#endif
        InputSystem.settings = simulatedInputSettings;

        // The test window can be behind the Editor. Keep only this synthetic device receiving its queued events.
        InputSystem.RegisterLayout("{\"name\":\""+TouchLayout+"\",\"extend\":\"Touchscreen\",\"runInBackground\":\"enabled\"}");
        touch=(Touchscreen)InputSystem.AddDevice(TouchLayout);
    }
    static Vector2 Pad(string name)
    {
        var p=Object.FindObjectsByType<FingerControl>().Single(c=>c.action==name);
        return RectTransformUtility.WorldToScreenPoint(null,p.transform.position);
    }
    [UnityTest]
    public IEnumerator ExpandedHitAreasAndMovingAimSurviveFocusChanges()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        AddTestTouchscreen();
        Time.timeScale=0;
        Canvas.ForceUpdateCanvases();
        foreach(var control in Game.UI.Body.GetComponentsInChildren<FingerControl>())
        {
            var hit=control.hit;
            var results=new System.Collections.Generic.List<RaycastResult>();
            foreach(var direction in new[]{Vector2.left,Vector2.right,Vector2.up,Vector2.down})
            {
                var point=RectTransformUtility.WorldToScreenPoint(null,hit.TransformPoint(direction*hit.rect.width*.49f));
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},results);
                Assert.That(results.Count,Is.EqualTo(1),control.action);
                Assert.That(results[0].gameObject.GetComponentInParent<FingerControl>(),Is.SameAs(control));
            }
        }
        var move=Pad("Move");
        var shoot=Pad("Attack");
        Finger(1,TouchPhase.Began,move);
        Finger(2,TouchPhase.Began,shoot);
        yield return null;
        Finger(1,TouchPhase.Moved,move+Vector2.right*Screen.height*.07f);
        for(int i=0;i<8;i++)
        {
            Vector2 direction=Quaternion.Euler(0,0,i*45)*Vector3.right;
            Finger(2,TouchPhase.Moved,shoot+direction*Screen.height*.07f);
            yield return Until(()=>Game.Input.Fire && Game.Input.Move.x>.2f &&
                Vector2.Dot(Game.Input.Aim,direction)>.99f,"Moving aim "+i);
        }
        Finger(3,TouchPhase.Began,Pad("Special"));
        yield return null;
        yield return null;
        Assert.That(Game.Input.Take("Special"),Is.True);
        Assert.That(Game.Input.Fire && Game.Input.Move.x>.2f);
        Game.SendMessage("OnApplicationFocus",false);
        Game.SendMessage("OnApplicationPause",true);
        Assert.That(Game.Input.Move,Is.EqualTo(Vector2.zero));
        Assert.That(Game.Input.Fire,Is.False);
        Game.SendMessage("OnApplicationFocus",true);
        Assert.That(Game.Modal && !Game.Input.Ready);
        for(int id=1;id<=3;id++)Finger(id,TouchPhase.Canceled,move);
        Game.SendMessage("OnApplicationPause",false);
        yield return Until(()=>Game.Input.Ready,"Focus restored");
        Button("Resume").onClick.Invoke();
        yield return StageReady("bayan");
        Assert.That(Game.Input.Aim,Is.EqualTo(Vector2.zero));
        Assert.That(Game.Input.Move,Is.EqualTo(Vector2.zero));
    }

    [UnityTest]
    public IEnumerator ThreePointersOnBayanControlsRemainIndependent()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return Until(()=>Game && Game.Input.Context==Context.Stage && Game.Input.Ready,"Stage ready");
        var hero=Object.FindAnyObjectByType<JuanActor>();
        yield return Until(()=>hero.Grounded,"Juan lands on the road");
        float start=hero.Foot.x;
        AddTestTouchscreen();
        Vector2 move=Pad("Move"),fire=Pad("Attack"),jump=Pad("Jump");
        Finger(1,TouchPhase.Began,move);Finger(2,TouchPhase.Began,fire);
        yield return null; yield return null;
        Finger(1,TouchPhase.Moved,move+Vector2.right*70);Finger(3,TouchPhase.Began,jump);
        yield return Until(()=>hero.Foot.y>.25f && hero.Foot.x>start+.05f && Game.Input.Fire,"Move + fire + jump");
        Finger(3,TouchPhase.Ended,jump);
        yield return null;yield return null;
        Assert.That(Game.Input.Fire && Game.Input.Move.x>.2f,Is.True);
        Vector2 dodge=Pad("Dodge");
        Finger(4,TouchPhase.Began,dodge);
        yield return Until(()=>hero.DodgeRemaining>0 &&
            Mathf.Abs(hero.Body.linearVelocity.x-Game.Balance.dodgeSpeed)<.05f &&
            Game.Input.Fire && Game.Input.Move.x>.2f,"Move + fire + dodge");
        Vector2 outside=dodge+Vector2.up*Screen.height*.32f;
        Finger(4,TouchPhase.Moved,outside);yield return null;
        Finger(4,TouchPhase.Ended,outside);yield return null;
        Assert.That(Game.Input.Fire && Game.Input.Move.x>.2f,Is.True);
        Finger(2,TouchPhase.Canceled,fire);Finger(1,TouchPhase.Ended,move);
        yield return Until(()=>!Game.Input.Fire && Game.Input.Move.sqrMagnitude<.02f,"No stuck controls");
    }
    [UnityTest]
    public IEnumerator CanceledFingerWithdrawsItsBufferedActionAndHeldAttack()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");yield return StageReady("bayan");
        var input=Game.Input;
        AddTestTouchscreen();
        Time.timeScale=0; // Let UGUI see the presses before the next simulation step.
        Vector2 move=Pad("Move"),fire=Pad("Attack"),jump=Pad("Jump");
        Finger(1,TouchPhase.Began,move);Finger(2,TouchPhase.Began,fire);Finger(3,TouchPhase.Began,jump);
        yield return Until(()=>input.JumpHeld && input.Fire,"Three fingers assigned");
        Finger(1,TouchPhase.Moved,move+Vector2.right*75);
        Finger(2,TouchPhase.Canceled,fire);Finger(3,TouchPhase.Canceled,jump);
        yield return Until(()=>!input.JumpHeld && input.Move.x>.25f,"Only the stick remains held");
        Assert.That(input.Take("Jump"),Is.False,"An OS-canceled jump must not survive as a short tap");
        Assert.That(input.Fire,Is.False,"Canceling the firing finger releases the held attack");
        Time.timeScale=1;
        yield return new WaitForFixedUpdate();
        Assert.That(Game.StageUnderTest.Juan.Grounded,Is.True);
        Finger(1,TouchPhase.Ended,move);yield return null;
    }

    [UnityTest]
    public IEnumerator CurrentMovesTheBancaRouteWithoutInputAndPauseStopsIt()
    {
        Stage("river",false);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return Until(()=>Game && Game.Input.Context==Context.Stage && Game.Input.Ready,"River ready");
        var panorama=GameObject.Find("Connected panorama").transform;
        var painting=panorama.GetComponent<StagePanorama>();
        int firstFrame=painting.FrameIndex;
        var hero=Object.FindAnyObjectByType<JuanActor>();
        yield return Until(()=>hero.Grounded && panorama.position.x<-.25f,"Idle on moving current");
        yield return Until(()=>painting.FrameIndex!=firstFrame,"Water animation advances while Juan stands still");
        var position=panorama.position;
        Game.Pause();yield return new WaitForSecondsRealtime(.25f);
        Assert.That(panorama.position,Is.EqualTo(position));
        Button("Resume").onClick.Invoke();
        yield return Until(()=>panorama.position.x<position.x-.1f,"Current resumes");
    }
    [UnityTest]
    public IEnumerator FinalBossRevivesAtItsFootThenResolvesTheSavedEnding()
    {
        Stage("mountain",true);
        yield return SceneManager.LoadSceneAsync("Volcano");
        EnemyActor boss=null;
        yield return Until(()=> (boss=Object.FindObjectsByType<EnemyActor>().FirstOrDefault(e=>e.Boss))!=null,"Final boss");
        Vector2 position=boss.Foot;boss.Damage(1000,false);boss.Damage(1000,false);
        Assert.That(Game.Save.pendingEnding,Is.Empty);
        yield return Until(()=>boss.Kind=="eclipse" && boss.HP==100,"Eclipse refill");
        Assert.That(Vector2.Distance(position,boss.Foot),Is.LessThan(.05f));
        boss.Damage(1000,false);
        yield return Until(()=>Game.Modal && Game.Save.pendingEnding=="bad","Stage clear follows final disappearance");
        Button("Continue").onClick.Invoke();
        yield return Until(()=>SceneManager.GetActiveScene().name=="Ending" && Game.Save.pendingEnding=="bad","Bad ending after disappearance");
        var loaded=new CampaignStore(directory).Load();
        Assert.That(loaded.pendingEnding,Is.EqualTo("bad"));Assert.That(loaded.mapState,Is.EqualTo(5));
        yield return ReadEndingPanels("bad");
    }

    [UnityTest]
    public IEnumerator AimedTouchFlickFiresFromTheDrawnHandInAllEightDirections()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
#if UNITY_EDITOR
        yield return Until(() => Game && !Game.Busy && Game.StageUnderTest != null, "Bayan available");
        if (!Application.isFocused)
        {
            Game.SendMessage("OnApplicationFocus", true);
            var paused = Game.UI.Body.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == "Resume");
            if (paused) paused.onClick.Invoke();
        }
#endif
        yield return StageReady("bayan");
        var run=Game.StageUnderTest;
        var art=run.Juan.Art;
        Vector2 launch=Vector2.zero,hand=Vector2.zero,velocity=Vector2.zero;
        string pose=null;
        art.Marker+=(marker,frame)=>
        {
            if(marker!="release_shot")return;
            var bolt=run.Bolts.BoltsUnderTest.Single(b=>b.player && b.live);
            launch=bolt.p;velocity=bolt.v;hand=art.Socket(frame);pose=art.Clip.id;
        };
        for(int i=0;i<Illustrations.Directions.Length;i++)
        {
            run.Bolts.Clear();pose=null;
            var aim=(Vector2)(Quaternion.Euler(0,0,i*45)*Vector3.right);
            Assert.That(Game.Input.Down("Attack",9),Is.True);
            Game.Input.Drag("Attack",9,aim);
            Game.Input.Up("Attack",9);
            yield return Until(()=>pose!=null,"Release toward "+Illustrations.Directions[i]);
            Assert.That(pose,Does.EndWith("_"+Illustrations.Directions[i]));
            Assert.That(Vector2.Distance(launch,hand),Is.LessThan(.001f));
            Assert.That(Vector2.Dot(velocity.normalized,aim),Is.GreaterThan(.999f));
            yield return Until(()=>!art.Clip.id.StartsWith("juan/shoot_"),"Finish the current shooting pose");
        }
    }

    [UnityTest]
    public IEnumerator FastTapSurvivesUntilPhysicsAndReskinReleasesOnlyOneBolt()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return Until(()=>Game && Game.Input.Context==Context.Stage && Game.Input.Ready,"Bayan stage initialized");
        var hero=Object.FindAnyObjectByType<JuanActor>();
        yield return Until(()=>hero && hero.Grounded && Game.Input.Ready,"Ground and input ready");
        // Leave room to reverse and dodge west while the shot is winding up.
        Game.Input.Down("Move",12);
        Game.Input.Drag("Move",12,Vector2.right);
        yield return Until(()=>hero.Foot.x>=7,"Open stretch of road");
        Game.Input.Up("Move",12);
        int shots=0;long releasedCast=0;
        hero.Art.Marker+=(name,cel)=>{if(name=="release_shot"){shots++;releasedCast=hero.Art.Instance;}};
        Assert.That(Game.Input.Down("Attack",11),Is.True);
        Game.Input.Up("Attack",11);
        yield return Until(()=>hero.Art.Clip.id.StartsWith("juan/shoot_"),"Tapped shot begins");
        long initial=hero.Art.Instance;
        Game.Input.Down("Move",12);Game.Input.Drag("Move",12,Vector2.left);
        Game.Input.Down("Jump",13);Game.Input.Down("Dodge",14);
        yield return Until(()=>shots>0,"Release after changing movement and facing");
        Assert.That(releasedCast,Is.EqualTo(initial));
        var bolts=ActiveBolts();
        Assert.That(bolts.Length,Is.EqualTo(1),"One live shot on the open road");
        Assert.That(bolts[0].right.x,Is.GreaterThan(.95f),"Turning west after the tap must leave the eastbound shot intact");
        Game.Input.Up("Move",12);Game.Input.Up("Jump",13);Game.Input.Up("Dodge",14);
        yield return new WaitForSeconds(.45f);
        Assert.That(shots,Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator HoldingThroughStorybookReplayPreservesThePendingCampaignStory()
    {
        var c=Stage("bayan",false);c.Win("bayan");
        Assert.That(new CampaignStore(directory).Save(c),Is.True);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>SceneManager.GetActiveScene().name=="MainMenu" && Game && !Game.Busy,"Menu");
        Button("Play").onClick.Invoke();
        Button("Storybook").onClick.Invoke();Button("Life in the bayan").onClick.Invoke();
        yield return Until(()=>Game.Input.Context==Context.Comic && Game.Input.Ready,"Storybook replay");
        yield return HoldComic();
        yield return Until(()=>SceneManager.GetActiveScene().name=="MainMenu" && !Game.Busy,"Return to menu");
        Button("Play").onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return Until(()=>Game.Input.Context==Context.Comic && Game.Input.Ready,"Pending home comic");
        yield return HoldComic();
        yield return Until(()=>Game.Input.Context==Context.Map && !Game.Busy,"Night map");
        Assert.That(Game.Save.stories,Does.Contain("home"));
        Assert.That(Game.Save.mapState,Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator RiverFallRestoresTheDeckAtTheRouteCheckpoint()
    {
        var c=Stage("river",false);c.checkpoint="route";c.equipped="piercing";
        Assert.That(new CampaignStore(directory).Save(c),Is.True);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return Until(()=>Game && Game.Input.Ready && Game.Input.Context==Context.Stage,"River controls");
        var hero=Object.FindAnyObjectByType<JuanActor>();
        hero.Body.position=new Vector2(.95f,.05f);
        yield return Until(()=>hero.Dead && Game.Modal,"Water defeat and retry");
        Button("Retry").onClick.Invoke();
        yield return Until(()=>!Game.Busy && Game.Input.Context==Context.Stage && Object.FindAnyObjectByType<JuanActor>()!=hero,"New crossing");
        var restored=Object.FindAnyObjectByType<JuanActor>();
        yield return Until(()=>restored.Grounded && Game.Input.Ready,"Standing on restored banca");
        float route=-GameObject.Find("Connected panorama").transform.position.x;
        Assert.That(route,Is.InRange(69f,74f));Assert.That(restored.HP,Is.EqualTo(3));
        Assert.That(Game.Save.equipped,Is.EqualTo("piercing"));
    }

    [UnityTest]
    public IEnumerator PlayerDeathOnTheEclipseLethalStepKeepsTheBossCheckpoint()
    {
        Stage("mountain",true);
        yield return SceneManager.LoadSceneAsync("Volcano");
        EnemyActor boss=null;
        yield return Until(()=>(boss=Object.FindObjectsByType<EnemyActor>().FirstOrDefault(e=>e.Boss))!=null,"First form");
        boss.Damage(1000,false);
        yield return Until(()=>boss.Kind=="eclipse" && boss.HP==100,"Eclipse");
        var hero=Object.FindAnyObjectByType<JuanActor>();
        boss.Damage(1000,false);hero.Hit(999,99,true);
        yield return Until(()=>Game.Modal && !Game.Busy,"Defeat screen");
        var saved=new CampaignStore(directory).Load();
        Assert.That(saved.attempt,Is.EqualTo("mountain"));Assert.That(saved.checkpoint,Is.EqualTo("boss"));
        Assert.That(saved.pendingEnding,Is.Empty);Assert.That(saved.clears,Does.Not.Contain("mountain"));
        Button("Retry").onClick.Invoke();
        yield return Until(()=>Object.FindObjectsByType<EnemyActor>().Any(e=>e.Boss && e.Kind=="mangkukulam" && e.HP==100),"Both lives reset");
    }

    [UnityTest]
    public IEnumerator EndingWaitsForADurableSaveAfterAnInterruptedWrite()
    {
        var campaign=Stage("mountain",true);
        campaign.keys.AddRange(Campaign.Stages);
        var store=new CampaignStore(directory);
        Assert.That(store.Save(campaign),Is.True);
        yield return SceneManager.LoadSceneAsync("Volcano");
        yield return StageReady("mountain");
        var boss=Game.StageUnderTest.EnemiesUnderTest.Single(e=>e.Boss);
        boss.Damage(1000,false);
        yield return Until(()=>boss.Kind=="eclipse" && boss.HP==100,"Eclipse revival");
        // A directory at the temporary file path makes the real file write fail on each platform.
        string unavailable=Path.Combine(directory,"campaign.json.tmp");
        Directory.CreateDirectory(unavailable);
        boss.Damage(1000,false);
        yield return Until(()=>Game.UI.Safe.Find("Save recovery") && Game.Input.Ready,"Recoverable write failure");
        Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("Volcano"));
        Assert.That(Game.Save.pendingEnding,Is.EqualTo("good"));
        Assert.That(Game.Modal && Time.timeScale==0,Is.True);
        Assert.That(store.Load().checkpoint,Is.EqualTo("boss"));
        var retry=Button("Retry save");
        retry.onClick.Invoke();
        Assert.That(store.Load().pendingEnding,Is.Empty);
        Game.SendMessage("OnApplicationPause",true);Game.SendMessage("OnApplicationPause",false);
        yield return Until(()=>Game.Input.Ready,"Released controls after backgrounding");
        Directory.Delete(unavailable);
        retry.onClick.Invoke();retry.onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return Until(()=>!Game.Busy && SceneManager.GetActiveScene().name=="Ending","Durable ending playback");
        var restored=store.Load();
        Assert.That(restored.pendingStory,Is.EqualTo("good"));
        Assert.That(restored.pendingEnding,Is.EqualTo("good"));
        Assert.That(restored.clears.Count(s=>s=="mountain"),Is.EqualTo(1));
        Assert.That(restored.endings,Is.Empty);
    }

    [UnityTest]
    public IEnumerator FourSavedIslandKeysSelectTheGoodComicAfterTheFinalFight()
    {
        var c=Stage("mountain",true);
        c.keys.AddRange(Campaign.Stages);
        Assert.That(new CampaignStore(directory).Save(c),Is.True);
        yield return SceneManager.LoadSceneAsync("Volcano");
        EnemyActor boss=null;
        yield return Until(()=>(boss=Object.FindObjectsByType<EnemyActor>().FirstOrDefault(e=>e.Boss))!=null,"First form");
        boss.Damage(1000,false);
        yield return Until(()=>boss.Kind=="eclipse" && boss.HP==100,"Eclipse");
        Assert.That(Object.FindObjectsByType<SpriteRenderer>().Any(r=>r.name.StartsWith("Keys/")),Is.False);
        boss.Damage(1000,false);
        yield return Until(()=>Game.Save.pendingEnding=="good" && Game.Modal,"Good ending earned");
        Button("Continue").onClick.Invoke();
        yield return Until(()=>SceneManager.GetActiveScene().name=="Ending","Good ending");
        var saved=new CampaignStore(directory).Load();
        Assert.That(saved.keys.Distinct().Count(),Is.EqualTo(4));Assert.That(saved.pendingStory,Is.EqualTo("good"));
    }

    [UnityTest]
    public IEnumerator ComicDiscardsHeldTouchesWhenTheAppLosesFocus()
    {
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(() => Game && !Game.Busy && SceneManager.GetActiveScene().name == "MainMenu", "Menu");
        Button("Play").onClick.Invoke();
        Button("New game").onClick.Invoke();
        yield return Until(() => !Game.Busy && Game.Input.Context == Context.Comic && Game.Input.Ready, "Prologue");
        TurnComicPanel();
        yield return Until(() => Game.Input.Ready, "Second panel ready");

        var viewport=Game.UI.Body.Find("Comic frame").gameObject;
        var point=ComicSide(1);
        var held=new PointerEventData(EventSystem.current){position=point,pressPosition=point};
        ExecuteEvents.Execute(viewport,held,ExecuteEvents.pointerDownHandler);
        Game.SendMessage("OnApplicationPause",true);
        yield return new WaitForSecondsRealtime(1.1f);
        Assert.That(Game.Save.pendingStory,Is.EqualTo("prologue"));
        Assert.That(Game.UI.Body.GetComponentsInChildren<Button>(true),Is.Empty);
        Game.SendMessage("OnApplicationPause",false);
        yield return Until(()=>Game.Input.Ready,"Comic accepts input after returning to the app");
        ExecuteEvents.Execute(viewport,held,ExecuteEvents.pointerUpHandler);

        Assert.That(Game.Save.storyPanel,Is.EqualTo(1));
        AssertComicPanel("prologue",1);
        Game.Pause();
        Assert.That(Game.Modal,Is.False);
        yield return HoldComic();
        yield return Until(() => !Game.Busy && Game.Input.Context == Context.Map, "Comic skip reaches the map");
        Assert.That(Game.Save.stories.Count(story => story == "prologue"), Is.EqualTo(1));
    }
}
