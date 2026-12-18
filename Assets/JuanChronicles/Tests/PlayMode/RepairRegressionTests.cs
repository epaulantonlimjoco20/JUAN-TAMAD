using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.Profiling;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public partial class CampaignPlayTests
{
    [UnityTest]
    public IEnumerator LongRiverDeckStaysRegisteredAndARealBoltHitsBakunawa()
    {
        Stage("river",true);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return StageReady("river");
        var scene=Object.FindAnyObjectByType<ChronicleScene>();
        var run=Game.StageUnderTest;
        var hull=scene.canoe.transform;
        var audioSources=Game.GetComponents<AudioSource>();
        yield return new WaitForSecondsRealtime(.7f);
        var ambience=audioSources.Single(source=>source.loop && source.clip && source.clip.name=="river");
        var score=audioSources.Single(source=>source.loop && source.clip && source.isPlaying && source!=ambience);
        Assert.That(ambience.isPlaying,Is.True);
        Game.Pause();
        Button("Settings").onClick.Invoke();
        var sliders=Game.UI.Body.GetComponentsInChildren<Slider>();
        sliders.Single(slider=>slider.name=="Music volume").value=.35f;
        sliders.Single(slider=>slider.name=="Sound effects").value=.47f;
        Assert.That(score.volume,Is.EqualTo(.35f*.69f).Within(.001f));
        Assert.That(ambience.volume,Is.EqualTo(Game.Audio.EnvironmentLevel*.68f).Within(.001f));
        Assert.That(AudioListener.pause,Is.True);
        Button("Back").onClick.Invoke();
        Button("Resume").onClick.Invoke();
        yield return Until(()=>Game.Input.Ready && !Game.Modal,"Return from audio settings");
        Game.Audio.Play("shot");
        var sound=audioSources.First(source=>source.isPlaying && source.clip && source.clip.name.StartsWith("snap"));
        Assert.That(sound.volume,Is.EqualTo(.47f*.80f).Within(.001f));
        Assert.That(sound.isPlaying && ambience.isPlaying,Is.True);
        float px=540f/(scene.view.orthographicSize*2);
        Assert.That(hull.parent,Is.SameAs(scene.deck.transform));
        Assert.That(scene.canoe.sprite.rect.size,Is.EqualTo(new Vector2(2065,281)));
        Assert.That(scene.canoe.sprite.bounds.size.x*hull.lossyScale.x*px,Is.EqualTo(130).Within(.05f));
        Assert.That(scene.canoe.sprite.bounds.size.y*hull.lossyScale.y*px,Is.EqualTo(22.33f).Within(.05f));
        var before=hull.position;
        yield return new WaitForSeconds(.35f);
        Assert.That(hull.position,Is.Not.EqualTo(before),"The rim and its collider share the swell.");
        Assert.That(hull.localPosition.sqrMagnitude,Is.LessThan(.00001f));
        Assert.That(run.Juan.Grounded,Is.True);
        var boss=run.EnemiesUnderTest.Single(enemy=>enemy.Boss);
        yield return Until(()=>boss.Hittable,"Bakunawa emerges");
        var bossArt=boss.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        var atlas=JsonUtility.FromJson<AtlasProbeData>(Resources.Load<TextAsset>("Chronicles/JTPlayback").text);
        var swim=atlas.bindings.Single(item=>item.id=="r_bakunawa/coil_W");
        var sheet=bossArt.sprite.texture;
        Assert.That(atlas.tracks[swim.track].frames.Any(f=>
            sheet.name==atlas.sheets[f.page] && bossArt.sprite.rect==new Rect(
                f.x*sheet.width/2048f,f.y*sheet.height/2048f,f.w*sheet.width/2048f,f.h*sheet.height/2048f)),Is.True,
            "The exposed boss uses a Bakunawa swimming cel");
        Assert.That(bossArt.bounds.max.y-run.RiverSurface,Is.GreaterThan(7.6f),"Bakunawa fills the right side vertically");
        Assert.That(bossArt.bounds.min.x,Is.GreaterThan(run.ArenaCenter));
        Assert.That(scene.view.WorldToViewportPoint(bossArt.bounds.max).x,Is.LessThan(.99f));
        yield return IslandFrame("Bakunawa above the river");
        int hp=boss.HP;
        Vector2 muzzle=run.Juan.Center+Vector2.up*.31f;
        run.Bolts.FirePlayer(muzzle,(boss.Center-muzzle).normalized*Game.Balance.shotSpeed,"juan/lazy_blast_E","",1);
        yield return Until(()=>boss.HP==hp-1,"A shot launched from the boat reaches the exposed body.");
    }

    [UnityTest]
    public IEnumerator DraggedControlPlacementRoundTripsAndResetRestoresTheDefaults()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Main menu");
        using var capture = ReviewCapture.Begin("controls");
        bool recording = ReviewCapture.Active;
        ReviewCapture.Chapter("Open the control editor");
        if (recording) yield return new WaitForSecondsRealtime(.6f);
        Button("Settings").onClick.Invoke();
        if (recording) yield return new WaitForSecondsRealtime(.7f);
        Button("Controls").onClick.Invoke();
        if (recording) yield return new WaitForSecondsRealtime(.7f);
        Button("Customize").onClick.Invoke();
        if (recording) yield return new WaitForSecondsRealtime(.7f);
        Canvas.ForceUpdateCanvases();
        var drag=Game.UI.Body.GetComponentsInChildren<ControlPositionDrag>().Single(item=>item.ActionName=="Move");
        var rect=(RectTransform)drag.transform;
        var pointer=new PointerEventData(EventSystem.current)
        {
            position=RectTransformUtility.WorldToScreenPoint(null,rect.position)
        };
        drag.OnBeginDrag(pointer);
        Vector2 original = pointer.position;
        ReviewCapture.Chapter("Drag the movement control");
        for (int i = 1; i <= 9; i++)
        {
            pointer.position = original + new Vector2(5, 3) * i;
            ReviewCapture.Mark(pointer.position, "Movement");
            drag.OnDrag(pointer);
            if (recording) yield return new WaitForSecondsRealtime(.083f);
        }
        ReviewCapture.Chapter("Adjust Movement size and opacity");
        foreach (var slider in Game.UI.Body.GetComponentsInChildren<Slider>())
        {
            float goal = slider.name == "Button size" ? 1.24f : .52f;
            float start = slider.value;
            for (int i = 1; i <= 10; i++)
            {
                slider.value = Mathf.Lerp(start, goal, i / 10f);
                ReviewCapture.Mark(slider.handleRect, slider.name);
                if (recording) yield return new WaitForSecondsRealtime(.084f);
            }
        }
        if (recording) yield return new WaitForSecondsRealtime(.84f);
        Assert.That(rect.anchorMin.x,Is.GreaterThan(ControlPlacement.Default("Move").x));
        var expected=rect.anchorMin;
        Button("Apply").onClick.Invoke();
        var stored=new CampaignStore(directory).Load();
        Assert.That(stored.settings.placement.Position("Move"),Is.EqualTo(expected));
        Assert.That(stored.settings.placement.Read("Move").Scale, Is.EqualTo(1.24f));
        Assert.That(stored.settings.placement.Read("Move").Opacity, Is.EqualTo(.52f));
        Assert.That(stored.settings.placement.Read("Attack").Scale, Is.EqualTo(1));
        if (recording) yield return new WaitForSecondsRealtime(.7f);
        Button("Back").onClick.Invoke();
        Button("Play").onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return StageReady("bayan");
        Assert.That(((RectTransform)Game.UI.Body.Find("Movement/Move")).anchorMin,Is.EqualTo(expected));
        ReviewCapture.Chapter("Saved settings in gameplay");
        if (recording)
        {
            yield return new WaitForSecondsRealtime(2.2f);
            capture.Dispose();
        }
        Game.Pause();
        Button("Settings").onClick.Invoke();
        Button("Controls").onClick.Invoke();
        Button("Customize").onClick.Invoke();
        Button("Reset defaults").onClick.Invoke();
        Button("Apply").onClick.Invoke();
        Assert.That(new CampaignStore(directory).Load().settings.placement.Position("Move"),Is.EqualTo(ControlPlacement.Default("Move")));
    }

    [UnityTest]
    public IEnumerator PendingComicResumesAtTheExactSavedPanel()
    {
        var store=new CampaignStore(directory);
        var legacy=Campaign.New(37,null);
        legacy.storyPanel=5;
        Assert.That(store.Save(legacy),Is.True);
        yield return SceneManager.LoadSceneAsync("Comic");
        yield return Until(()=>Game && !Game.Busy && Game.Input.Ready && Game.Input.Context==Context.Comic,"Prologue");
        AssertComicPanel("prologue",5);
        TurnComicPanel();
        TurnComicPanel();
        Assert.That(store.Load().storyPanel,Is.EqualTo(6));
        Object.Destroy(Game.gameObject);
        yield return null;
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Restarted menu");
        Button("Play").onClick.Invoke();
        Button("Continue").onClick.Invoke();
        yield return Until(()=>!Game.Busy && Game.Input.Ready && Game.Input.Context==Context.Comic,"Resume prologue");
        AssertComicPanel("prologue",6);
        TurnComicPanel(-1);
        yield return Until(()=>Game.Input.Ready,"Release previous");
        Assert.That(store.Load().storyPanel,Is.EqualTo(5));
        AssertComicPanel("prologue",5);
        Assert.That(Game.UI.Body.GetComponentsInChildren<Button>(true),Is.Empty);
    }

    [UnityTest]
    public IEnumerator ReducedMotionAdvancesOnlyTheTransparentEffects()
    {
        var saved=Stage("bayan",false);
        saved.settings.reducedMotion=true;
        Assert.That(new CampaignStore(directory).Save(saved),Is.True);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var art=Object.FindAnyObjectByType<ChronicleScene>().panorama;
        var painting=art.plate.sprite;
        int before=art.FrameIndex;
        yield return Until(()=>art.FrameIndex!=before,"Reduced-motion effects advance");
        Assert.That(art.plate.sprite,Is.SameAs(painting));
        Assert.That(art.plate.GetComponentsInChildren<SpriteRenderer>().Length,Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator IslandPathConfinementKeepsJuanOnTheUnlockedShore()
    {
        var saved = Stage("river", false);
        saved.attempt = "";
        saved.returnNode = "river";
        saved.hasMapPosition = true;
        saved.mapX = (.510f - .5f) * 24;
        saved.mapY = (.5f - .205f) * 12;
        Assert.That(new CampaignStore(directory).Save(saved), Is.True);
        yield return SceneManager.LoadSceneAsync("Overworld");
        yield return Until(() => Game && Game.Input.Context == Context.Map && Game.Input.Ready, "Riverbank ready");
        var plate = Object.FindAnyObjectByType<ChronicleScene>().mapPlate;
        Assert.That(plate.sharedMaterial.IsKeywordEnabled("FOREST_TRAIL"),Is.True);
        Assert.That(plate.sharedMaterial.GetTexture("_ForestTrail"),
            Is.SameAs(Illustrations.Texture("Maps/cleared_trail_"+Game.Save.mapState)));
        CaptureStage("Cleared forest path");
        yield return null;
        var hero = GameObject.Find("Juan on the island").transform;
        Vector2 origin = hero.position;
        Game.Input.Down("Move", 10);
        Game.Input.Drag("Move", 10, new Vector2(.7f, -.7f));
        yield return new WaitForSecondsRealtime(.58f);
        Game.Input.Up("Move", 10);
        Assert.That(Vector2.Distance(origin, hero.position), Is.LessThan(.50f));
        Assert.That(Game.Save.unlockedStages, Does.Not.Contain("mountain"));
    }

    [UnityTest]
    public IEnumerator StoryAndCreditsHeadingsFitTheirMenuArtwork()
    {
        Stage("bayan", false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(() => Game && !Game.Busy && SceneManager.GetActiveScene().name == "MainMenu", "Menu ready");
        yield return new WaitForSecondsRealtime(.30f);
        foreach (string menu in new[] { "Credits", "Play" })
        {
            Button(menu).onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();
            var labels = Game.UI.Body.GetComponentsInChildren<Text>();
            var title = labels.Single(label => label.name == "Heading");
            Assert.That(title.text, Is.EqualTo(menu == "Credits" ? "Credits" : "Story\nMode"));
            Assert.That(title.font.name, Is.EqualTo("DynaPuff-SemiBold"));
            foreach (var label in labels)
            {
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1), label.text);
                Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1), label.text);
            }
            if(menu=="Play")
            {
                var slogan=labels.Single(l=>l.text=="Help Juan defend his bayan");
                Assert.That(slogan.font.name,Is.EqualTo("Fredoka-SemiBold"));
                Assert.That(slogan.GetComponent<Outline>(),Is.Not.Null);
                Assert.That(labels.Count(l=>l.font==slogan.font),Is.EqualTo(1));
                yield return new WaitForEndOfFrame();
                SaveFrame("Story Mode");
            }
            CaptureStage(menu == "Credits" ? "UI-Credits" : "UI-StoryMode");
            yield return null;
            Button("Back").onClick.Invoke();
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator IllustratedControlLessonsShowTheSavedPositionsAndReturnToSettings()
    {
        Stage("bayan", false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(() => Game && !Game.Busy && SceneManager.GetActiveScene().name == "MainMenu", "Menu ready");
        Game.Prefs.placement.UsePreset("Left-handed");
        var layout = JsonUtility.ToJson(Game.Prefs.placement);
        Button("Settings").onClick.Invoke();
        Button("Controls").onClick.Invoke();
        RectTransform CheckPreview(string areaName)
        {
            var backdrop = Game.UI.Full.Find("Illustrated background").GetComponent<RawImage>();
            Assert.That(backdrop.texture, Is.SameAs(Resources.Load<Texture2D>("Chronicles/Design/porch")));
            var picture = Game.UI.Body.GetComponentsInChildren<RawImage>().Single(image => image.name == "Gameplay backdrop");
            Assert.That(picture.texture, Is.SameAs(Resources.Load<Texture2D>(areaName=="Practice trail"?"Chronicles/Design/controls_trail":"JuanTamadBackgrounds/02-Haunted-Forest/Base")));
            var area = (RectTransform)picture.transform.parent;
            var cardRect = (RectTransform)area.parent;
            Assert.That(area.name, Is.EqualTo(areaName));
            Assert.That(cardRect.name, Is.EqualTo("Controls"));
            Assert.That(area.rect.width * area.rect.height, Is.LessThan(cardRect.rect.width * cardRect.rect.height * .4f));
            Assert.That(picture.rectTransform.rect.width, Is.LessThanOrEqualTo(area.rect.width));
            Assert.That(picture.rectTransform.rect.height, Is.LessThanOrEqualTo(area.rect.height));
            Assert.That(picture.rectTransform.rect.width / picture.rectTransform.rect.height,
                Is.EqualTo(picture.texture.width * picture.uvRect.width / (picture.texture.height * picture.uvRect.height)).Within(.01f));
            Assert.That(picture.transform.GetSiblingIndex(), Is.Zero);
            Assert.That(picture.raycastTarget, Is.False);
            return area;
        }
        var trail = CheckPreview("Practice trail");
        var card = trail.parent;
        var selector = card.Find("Lesson selector");
        var heading = card.Find("Lesson/Action").GetComponent<Text>();
        var instruction = card.Find("Lesson/Instruction").GetComponent<Text>();
        Assert.That(heading.text, Is.EqualTo("Move"));
        Assert.That(selector.childCount, Is.EqualTo(ControlPlacement.StageActions.Length));
        yield return new WaitForSecondsRealtime(.4f);
        CaptureStage("UI-HowToPlay");
        yield return null;
        foreach (string action in ControlPlacement.StageActions)
        {
            Button("Learn " + action).onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.That(heading.text, Is.EqualTo(ControlPlacement.Label(action)));
            Assert.That(instruction.text, Is.Not.Empty);
            Assert.That(instruction.preferredHeight, Is.LessThanOrEqualTo(instruction.rectTransform.rect.height + 1), action);
            Assert.That(selector.GetComponentsInChildren<Image>().Single(image => image.name == "Selected" && image.enabled)
                .transform.parent.name, Is.EqualTo("Learn " + action));
            var active = trail.Cast<RectTransform>().Single(child => child.gameObject.activeSelf && ControlPlacement.StageActions.Contains(child.name));
            Assert.That(active.name, Is.EqualTo(action));
            Assert.That(active.GetComponent<FingerControl>(), Is.Null);
            Assert.That(Vector2.Distance(active.anchorMin, Game.Prefs.placement.Position(action)), Is.LessThan(.09f), action);
        }
        Assert.That(JsonUtility.ToJson(Game.Prefs.placement), Is.EqualTo(layout));
        Button("Customize").onClick.Invoke();
        var editor = CheckPreview("Live preview");
        Assert.That(editor.GetComponentsInChildren<ControlPositionDrag>(), Has.Length.EqualTo(ControlPlacement.StageActions.Length));
        Assert.That(((RectTransform)editor).rect.width / ((RectTransform)editor).rect.height, Is.EqualTo(Game.UI.Safe.rect.width/Game.UI.Safe.rect.height).Within(.01f));
        yield return new WaitForSecondsRealtime(.3f);
        CaptureStage("UI-Customize-LeftHanded");
        yield return null;
        Button("How to play").onClick.Invoke();
        CheckPreview("Practice trail");
        Button("Back").onClick.Invoke();
        Assert.That(Button("Controls"), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator SettingsHasSeparateLabelsAndNoFireToggle()
    {
        Stage("bayan", false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(() => Game && !Game.Busy && SceneManager.GetActiveScene().name == "MainMenu", "Menu ready");
        var play = Button("Play").GetComponentInChildren<Text>();
        Assert.That(play.text, Is.EqualTo("Play"));
        Assert.That(play.font.name, Is.EqualTo("DynaPuff-SemiBold"));
        Assert.That(play.fontSize, Is.GreaterThanOrEqualTo(54));
        Assert.That(play.preferredWidth, Is.LessThanOrEqualTo(play.rectTransform.rect.width));
        Button("Settings").onClick.Invoke();
        yield return null;
        Canvas.ForceUpdateCanvases();
        var labels = Game.UI.Body.GetComponentsInChildren<Text>();
        Assert.That(labels.Any(label => label.text.IndexOf("Toggle fire", StringComparison.OrdinalIgnoreCase) >= 0), Is.False);
        var heading = labels.Single(label => label.name == "Title");
        Assert.That(heading.text, Is.EqualTo("Settings"));
        Assert.That(heading.font.name, Is.EqualTo("DynaPuff-SemiBold"));
        Assert.That(heading.fontSize, Is.GreaterThanOrEqualTo(34));
        Assert.That(labels.Single(label => label.text == "Music volume").font.name, Is.EqualTo("Carlito-Regular"));
        Assert.That(Button("30 FPS").GetComponentInChildren<Text>().font.name, Is.EqualTo("DynaPuff-SemiBold"));
        foreach (var label in labels)
        {
            Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1), label.text);
            Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1), label.text);
        }
        var safe = Game.UI.Safe;
        var originalMin = safe.anchorMin;
        var originalMax = safe.anchorMax;
        var surface = Game.UI.ScreenRoot.rect;
        float native = surface.width / surface.height;
        var corners = new Vector3[4];
        try
        {
            foreach (float aspect in new[] { 16f / 9f, 18f / 9f, 19.5f / 9f, 20f / 9f, 21f / 9f, 16f / 10f, 4f / 3f })
            {
                var display = new Vector2(Mathf.Min(1, aspect / native), Mathf.Min(1, native / aspect));
                safe.anchorMin = Vector2.one * .5f - display * .5f + Vector2.Scale(display, new Vector2(.022f, .016f));
                safe.anchorMax = Vector2.one * .5f + display * .5f - Vector2.Scale(display, new Vector2(.029f, .018f));
                yield return null;
                Canvas.ForceUpdateCanvases();
                var painting = Game.UI.Full.Find("Illustrated background").GetComponent<RawImage>();
                painting.rectTransform.GetWorldCorners(corners);
                Assert.That(corners[0].x, Is.LessThanOrEqualTo(.5f));
                Assert.That(corners[0].y, Is.LessThanOrEqualTo(.5f));
                Assert.That(corners[2].x, Is.GreaterThanOrEqualTo(Screen.width-.5f));
                Assert.That(corners[2].y, Is.GreaterThanOrEqualTo(Screen.height-.5f));
                Assert.That(painting.raycastTarget, Is.False);
                foreach (var label in labels)
                {
                    label.rectTransform.GetWorldCorners(corners);
                    Assert.That(safe.rect.Contains(safe.InverseTransformPoint(corners[0])), Is.True, label.text);
                    Assert.That(safe.rect.Contains(safe.InverseTransformPoint(corners[2])), Is.True, label.text);
                }
            }
        }
        finally
        {
            safe.anchorMin = originalMin;
            safe.anchorMax = originalMax;
        }
        yield return new WaitForSecondsRealtime(.29f);
        yield return new WaitForEndOfFrame();
        SaveFrame("Settings");
        CaptureStage("UI-Settings");
        yield return null;
        Button("30 FPS").onClick.Invoke();
        Assert.That(Application.targetFrameRate, Is.EqualTo(30));
        Assert.That(new CampaignStore(directory).Load().settings.lowFrameRate, Is.True);
        Button("60 FPS").onClick.Invoke();
        Assert.That(Application.targetFrameRate, Is.EqualTo(60));
        Assert.That(new CampaignStore(directory).Load().settings.lowFrameRate, Is.False);
        Assert.That(labels.Any(label => label.text == "Menu sounds"), Is.False);
        Assert.That(Game.UI.Body.GetComponentsInChildren<Selectable>().Any(item=>item.name=="Menu sounds"), Is.False);
        Assert.That(Game.GetComponents<AudioSource>().Any(source=>source.loop && source.clip &&
            source.clip.name=="call" && source.isPlaying), Is.True);
        Button("Camera shake").onClick.Invoke();
        var stored = new CampaignStore(directory).Load().settings;
        Assert.That(stored.disableCameraShake, Is.True);
        Button("Reduced motion").onClick.Invoke();
        Assert.That(new CampaignStore(directory).Load().settings.reducedMotion, Is.True);
        Assert.That(Button("Camera shake").interactable, Is.False);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator RepairEvidenceForEveryStageAndBoss()
    {
        var notes=new List<string> {"stage,encounter,frame_count,median_frame_ms,p95_frame_ms,total_allocated_bytes,mean_gc_bytes_per_frame"};
        const string root="Verification/PolishAfter";
        Directory.CreateDirectory(root);
        foreach(string id in Campaign.Stages)
        {
            int index=Campaign.Index(id);
            foreach (bool boss in new[] {false,true})
            {
                if(Game) { Object.Destroy(Game.gameObject);yield return null; }
                Stage(id,boss);
                yield return SceneManager.LoadSceneAsync(SceneNames[index]);
                yield return StageReady(id);
                var run=Game.StageUnderTest;
                var hero=run.Juan;
                if(!boss && id!="river")
                {
                    float x=id=="bayan"?50:id=="forest"?52:75;
                    hero.Body.position=new Vector2(x,.05f);
                    run.FrameCamera(0,true);
                    run.SpawnOrdinaryForTest(id=="bayan"?"v_tiyanak":id=="forest"?"f_forest_tiktik":"f_aswang",
                        new Vector2(x+4.15f,id=="forest"?2.75f:0));
                }
                if(!boss && id=="river")
                    run.SpawnOrdinaryForTest("r_flying_aswang",new Vector2(15,2.7f));
                string filename=Campaign.Names[index]+(boss?" - "+Campaign.BossNames[index]:" - route");
                yield return new WaitForSecondsRealtime(.72f);
                if(!boss && (id=="river" || id=="bayan"))
                {
                    for(int frame=0;frame<=40;frame+=5)
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(root,filename+(frame==0?"":$" {frame:D2}")+".png"));
                        yield return new WaitForSecondsRealtime(.13f);
                    }
                }
                else ScreenCapture.CaptureScreenshot(Path.Combine(root,filename+".png"));
                // Let the GPU readbacks and file writes finish before measuring frame pacing.
                yield return new WaitForSecondsRealtime(.36f);
                var samples=new List<float>(60);
                long allocations=0;
                using(var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1))
                    for(int frame=0;frame<60;frame++)
                    {
                        yield return null;
                        samples.Add(Time.unscaledDeltaTime*1000);
                        if(gc.Valid) allocations+=gc.LastValue;
                    }
                samples.Sort();
                notes.Add(FormattableString.Invariant(
                    $"{id},{(boss?"boss":"route")},{samples.Count},{samples[samples.Count/2]:F2},{samples[(int)(samples.Count*.95f)-1]:F2},{Profiler.GetTotalAllocatedMemoryLong()},{allocations/samples.Count}"));
                if(id=="river" && !boss)
                {
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(root,"Long River - compact HUD.png"));
                    yield return null;
                }
            }
        }
        File.WriteAllLines(Path.Combine(root,"Editor-frame-samples.csv"),notes);
        File.WriteAllText(Path.Combine(root,"Editor-renderer.txt"),$"{Application.unityVersion} | {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceType} | {Screen.width}x{Screen.height}");
        Object.Destroy(Game.gameObject);
        yield return null;
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Menu");
        Button("Settings").onClick.Invoke();
        Button("Controls").onClick.Invoke();
        Button("Customize").onClick.Invoke();
        yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(root,"Control layout.png"));
        yield return new WaitForSecondsRealtime(.25f);
    }
}
