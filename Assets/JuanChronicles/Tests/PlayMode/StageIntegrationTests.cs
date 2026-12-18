using System.Collections;
using System.IO;
using System.Linq;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

public partial class CampaignPlayTests
{
    [UnityTest]
    public IEnumerator PanoramasCoverBothEndsAtEveryLandscapeAspect()
    {
        foreach(var id in Campaign.Stages)
        {
            if(Game){Object.Destroy(Game.gameObject);yield return null;}
            Stage(id,false);
            yield return SceneManager.LoadSceneAsync(SceneNames[Campaign.Index(id)]);
            yield return StageReady(id);
            var scene=Object.FindAnyObjectByType<ChronicleScene>();
            var run=Game.StageUnderTest;
            var cam=scene.view;
            var art=scene.panorama;
            yield return Until(()=>run.Juan.Grounded,"Juan stands on a traversable surface");
            Assert.That(art.plate.sprite.texture.width,Is.EqualTo(4096));
            Assert.That(art.plate.sprite.rect.width,Is.EqualTo(2048),"Use only the unmirrored painting");
            Assert.That(art.plate.sharedMaterial.shader.name,Is.EqualTo("Anting Anting/Scenery"));
            Assert.That(art.plate.GetComponentsInChildren<SpriteRenderer>().Length,Is.EqualTo(2));
            // Idle cels have different trimmed bounds. Compare the same drawing at each
            // aspect to its authored size in the reference camera, without advancing time.
            var hero=run.Juan.Art;
            Assert.That(hero.Size,Is.EqualTo(1.055f).Within(.001f));
            Vector2 reference=(Vector2)hero.renderer.bounds.size/CameraFraming.ReferenceStageHeight;
            Assert.That(reference.y,Is.GreaterThan(0));
            foreach(float aspect in new[]{16f/9,18f/9,19.5f/9,20f/9,21f/9,16f/10})
            {
                cam.aspect=aspect;
                run.FrameCamera(0,true);
                var bounds=hero.renderer.bounds;
                var span=cam.WorldToViewportPoint(bounds.max)-cam.WorldToViewportPoint(bounds.min);
                Assert.That(span.y,Is.EqualTo(reference.y).Within(.001f),id+" Juan height");
                Assert.That(span.x*aspect,Is.EqualTo(reference.x).Within(.001f),id+" Juan width");
                foreach(float travel in new[]{0f,.5f,1f})
                {
                    art.Frame(cam,travel);
                    var b=art.plate.bounds;
                    float half=cam.aspect*cam.orthographicSize;
                    Assert.That(b.size.y,Is.EqualTo(art.sceneryScale*CameraFraming.ReferenceStageHeight).Within(.001f));
                    float crop=id=="river"?.58f:1f;
                    Assert.That(b.min.y,Is.EqualTo(cam.transform.position.y-cam.orthographicSize-
                        (b.size.y-2*cam.orthographicSize)*(1-crop)).Within(.001f));
                    float left=cam.transform.position.x-half,right=cam.transform.position.x+half;
                    Assert.That(b.min.x,Is.LessThanOrEqualTo(left+.001f));
                    Assert.That(b.max.x,Is.GreaterThanOrEqualTo(right-.001f));
                    Assert.That(b.size.x,Is.GreaterThan(half*4));
                    Assert.That(b.size.x/b.size.y,Is.EqualTo(2048f/art.plate.sprite.rect.height).Within(.001f));
                    if(travel==0)Assert.That(b.min.x,Is.EqualTo(left).Within(.001f));
                    if(travel==1)Assert.That(b.max.x,Is.EqualTo(right).Within(.001f));
                }
            }
            if(scene.ground)
            {
                var box=scene.ground.bounds;
                Assert.That(cam.WorldToViewportPoint(new Vector3(0,box.max.y)).y*540,Is.EqualTo(24).Within(.05f));
                for(float x=.5f;x<run.Config.length-.25f;x+=.5f)
                {
                    var hit=Physics2D.Raycast(new Vector2(x,5),Vector2.down,5.1f,1<<StageRun.WorldLayer);
                    Assert.That(hit.collider,Is.SameAs(scene.ground),id+" at "+x);
                }
                Assert.That(run.Root.GetComponentsInChildren<BoxCollider2D>().Count(c=>c.gameObject.layer==StageRun.WorldLayer),Is.EqualTo(3));
            }
            float fixedArtHeight=art.plate.bounds.size.y;
            cam.orthographicSize*=.9f;
            art.Frame(cam,.5f);
            Assert.That(art.plate.bounds.size.y,Is.EqualTo(fixedArtHeight).Within(.001f),"Scenery size is independent of camera zoom");
            cam.orthographicSize=fixedArtHeight*.75f;
            art.Frame(cam,.5f);
            Assert.That(art.plate.bounds.size.y,Is.GreaterThanOrEqualTo(cam.orthographicSize*2-.001f));
            int phase=art.FrameIndex;
            art.Tick(3f,false);
            Assert.That(art.FrameIndex,Is.EqualTo(phase),"36 frames wrap at 12 fps");
            cam.ResetAspect();
            run.FrameCamera(0,true);
            if(File.Exists("Temp/CaptureCorrectedJuan"))
            {
                if (id!="river")
                {
                    run.Input.Down("Move", 91);
                    run.Input.Drag("Move", 91, Vector2.right);
                    yield return Until(()=>run.Juan.Foot.x>4.3f,"Run onto the natural ground");
                }
                else yield return new WaitForSeconds(.6f);
                yield return new WaitForEndOfFrame();
                SaveFrame(id);
                run.Input.Up("Move",91);
            }
            if(id=="bayan" && File.Exists("Temp/CaptureJuanControlBackdrop"))
            {
                run.Juan.Body.position=new Vector2(26,0.05f);
                run.FrameCamera(1,true);
                yield return new WaitForSeconds(.42f);
                var hud=Game.UI.ScreenRoot.GetComponent<Canvas>();
                hud.enabled=false;
                yield return new WaitForEndOfFrame();
                Texture2D shot=ScreenCapture.CaptureScreenshotAsTexture();
                hud.enabled=true;
                Directory.CreateDirectory("Verification");
                File.WriteAllBytes("Verification/Controls gameplay.png",shot.EncodeToPNG());
                Object.Destroy(shot);
            }
            var controls=Game.UI.Body.GetComponentsInChildren<FingerControl>();
            CollectionAssert.AreEquivalent(ControlPlacement.StageActions,controls.Select(c=>c.action));
            Assert.That(controls.Single(c=>c.action=="Attack").knob,Is.Not.Null);
        }
    }

    [UnityTest]
    public IEnumerator RouteWavesVaryAcrossCampaignsAndReachAllFourStages()
    {
        foreach(var id in Campaign.Stages)
        {
            (string kind,float progress,float offset)[] previous=null;
            foreach(int seed in new[]{101,4093})
            {
                if(Game){Object.Destroy(Game.gameObject);yield return null;}
                var save=Stage(id,false);
                save.seed=seed;
                Assert.That(new CampaignStore(directory).Save(save),Is.True);
                yield return SceneManager.LoadSceneAsync(SceneNames[Campaign.Index(id)]);
                yield return StageReady(id);
                var run=Game.StageUnderTest;
                var arrivals=run.RouteArrivalsUnderTest.ToArray();
                Assert.That(arrivals,Has.Length.EqualTo(run.Config.spawns.Length*2));
                Assert.That(arrivals.Any(w=>w.offset<0) && arrivals.Any(w=>w.offset>0),Is.True,id+" arrivals from both sides");
                CollectionAssert.AreEquivalent(run.Config.spawns.Select(w=>w.actor).Distinct(), arrivals.Select(w=>w.kind).Distinct());
                Assert.That(arrivals.All(w=>w.progress<run.Config.bossGate),Is.True);
                if(previous!=null) CollectionAssert.AreNotEqual(previous,arrivals,id+" uses the campaign seed");
                previous=arrivals;
                if(id!="river")run.Juan.Body.position=new Vector2(arrivals[1].progress+.15f,.05f);
                yield return Until(()=>run.EnemiesUnderTest.Any(enemy=>!enemy.Boss),id+" ordinary enemy arrival");
                Assert.That(run.EnemiesUnderTest.Count,Is.LessThanOrEqualTo(4));
            }
        }
    }

    [UnityTest]
    public IEnumerator BayanRouteIsClearAndTikbalangHud()
    {
        Stage("bayan", false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var run = Game.StageUnderTest;
        run.Juan.Body.position = new Vector2(37, .05f);
        yield return new WaitForSeconds(.5f);
        run.FrameCamera(1, true);
        var groundMarks = run.Root.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.transform.parent.name == "f_effects/stomp_crack").ToArray();
        Assert.That(groundMarks, Is.Empty);
        Assert.That(run.Config.hazards,Is.Empty);
        var guide = Game.UI.Body.Find("Objective panel/Objective").GetComponent<Text>();
        Assert.That(guide.text, Is.EqualTo("Special raises your shield."));
        Assert.That(guide.preferredHeight, Is.LessThanOrEqualTo(guide.rectTransform.rect.height + 1));
        yield return new WaitForEndOfFrame();
        SaveFrame("Bayan route");

        Object.Destroy(Game.gameObject);
        yield return null;
        Stage("bayan", true);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var boss = Game.UI.Body.Find("Boss status/Boss plate/Boss").GetComponent<Text>();
        yield return Until(() => boss.isActiveAndEnabled && boss.text == "Tikbalang", "Boss name");
        Assert.That(Game.UI.Body.Find("Objective panel").gameObject.activeSelf, Is.False);
        Assert.That(Game.UI.Body.Find("Location"), Is.Null);
        Assert.That(boss.preferredHeight, Is.LessThanOrEqualTo(boss.rectTransform.rect.height + 1));
        Assert.That(Game.UI.Body.Find("Boss status/Boss health/Fill").GetComponent<Image>().fillAmount, Is.GreaterThan(0));
        yield return new WaitForSeconds(.5f);
        yield return new WaitForEndOfFrame();
        SaveFrame("Tikbalang");
    }

    [UnityTest]
    public IEnumerator VolcanoRouteDoesNotSpawnAmbientProjectiles()
    {
        Stage("mountain",false);
        yield return SceneManager.LoadSceneAsync("Volcano");
        yield return StageReady("mountain");
        var run=Game.StageUnderTest;
        Assert.That(run.Config.hazards,Is.Empty);
        run.Juan.Body.position=new Vector2(22,.05f);
        float end=Time.time+6.5f;
        while(Time.time<end)
        {
            Assert.That(run.Root.GetComponentsInChildren<SpriteRenderer>()
                .Any(r=>r.name=="Incoming rock"),Is.False);
            Assert.That(run.Bolts.BoltsUnderTest.Any(b=>b.live && b.art.Clip.id=="f_fx/boulder"),Is.False);
            yield return null;
        }
        foreach(float formerWard in new[]{46f,97f})
        {
            run.Juan.Body.position=new Vector2(formerWard,.05f);
            yield return new WaitForFixedUpdate();
            Assert.That(run.Root.GetComponentsInChildren<Transform>().Any(t=>t.name=="m_fx/ward"),Is.False);
        }
    }

    static void SaveFrame(string name)
    {
        if(!File.Exists("Temp/CaptureCorrectedJuan"))return;
        const string folder="Verification/CorrectedAndroid/Editor";
        Directory.CreateDirectory(folder);
        var texture=ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());
        Object.Destroy(texture);
    }

    [UnityTest]
    public IEnumerator PresetsRemainEditableAndPersistAcrossAllFourScenes()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        yield return Until(()=>Game && !Game.Busy && SceneManager.GetActiveScene().name=="MainMenu","Menu");
        var initial=JsonUtility.ToJson(Game.Prefs.placement);
        Button("Settings").onClick.Invoke();Button("Controls").onClick.Invoke();Button("Customize").onClick.Invoke();
        Button("Left-handed").onClick.Invoke();Button("Cancel").onClick.Invoke();
        Assert.That(JsonUtility.ToJson(Game.Prefs.placement),Is.EqualTo(initial),"Cancel discards edits");
        Button("Controls").onClick.Invoke();Button("Customize").onClick.Invoke();
        ControlPositionDrag PadEditor(string action)=>Game.UI.Body.GetComponentsInChildren<ControlPositionDrag>().Single(v=>v.ActionName==action);
        foreach(string preset in new[]{"Compact","Left-handed","Right-handed","Default"})
        {
            Button(preset).onClick.Invoke();
            var move=(RectTransform)PadEditor("Move").transform;
            var shoot=(RectTransform)PadEditor("Attack").transform;
            Assert.That(move.anchorMin.x>shoot.anchorMin.x,Is.EqualTo(preset=="Left-handed"));
            Assert.That(move.localScale.x,Is.EqualTo(move.parent.GetComponent<RectTransform>().rect.height/720f
                *(preset=="Compact"?.8f:1)).Within(.001f));
            Assert.That(shoot.localScale.x/move.localScale.x,Is.EqualTo(preset=="Right-handed"?1.15f:1).Within(.001f));
            Assert.That(move.GetComponent<CanvasGroup>().alpha,Is.EqualTo(.8f));
        }
        Button("Map controls").onClick.Invoke();
        var mapEditor=PadEditor("Interact");
        mapEditor.OnPointerDown(new PointerEventData(EventSystem.current));
        mapEditor.Move("Interact",new Vector2(.81f,.27f));
        Game.UI.Body.GetComponentsInChildren<Slider>().Single(t=>t.name=="Button size").value=1.22f;
        Button("Stage controls").onClick.Invoke();
        var editor=PadEditor("Attack");
        editor.OnPointerDown(new PointerEventData(EventSystem.current));
        editor.Move("Attack",((RectTransform)PadEditor("Jump").transform).anchorMin);
        Assert.That(Game.UI.Body.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("Controls overlap")),Is.True);
        Assert.That(Button("Apply").interactable,Is.False);
        editor.Move("Attack",new Vector2(.60f,.59f));
        Assert.That(Button("Apply").interactable,Is.True);
        var slider=Game.UI.Body.GetComponentsInChildren<Slider>().Single(t=>t.name=="Button opacity");
        slider.value=.62f;
        Button("Apply").onClick.Invoke();
        var saved=new CampaignStore(directory).Load().settings;
        Assert.That(saved.placement.Position("Interact"),Is.EqualTo(new Vector2(.81f,.27f)));
        Assert.That(saved.placement.Read("Interact").Scale,Is.EqualTo(1.22f).Within(.001f));
        var snapshot=JsonUtility.ToJson(saved.placement);
        foreach(var id in Campaign.Stages)
        {
            Object.Destroy(Game.gameObject);yield return null;
            var campaign=Stage(id,false);campaign.settings=saved;
            Assert.That(new CampaignStore(directory).Save(campaign),Is.True);
            yield return SceneManager.LoadSceneAsync(SceneNames[Campaign.Index(id)]);
            yield return StageReady(id);
            var shoot=(RectTransform)Game.UI.Body.Find("Actions/Attack");
            Assert.That(shoot.anchorMin,Is.EqualTo(new Vector2(.60f,.59f)));
            Assert.That(shoot.GetComponent<CanvasGroup>().alpha,Is.EqualTo(.62f));
            Assert.That(Game.UI.Body.Find("Actions/Interact"),Is.Null);
            var module=shoot.GetComponent<FingerControl>();
            var center=RectTransformUtility.WorldToScreenPoint(null,shoot.position);
            var corner=RectTransformUtility.WorldToScreenPoint(null,shoot.TransformPoint(shoot.rect.max*.95f));
            Assert.That(module.IsRaycastLocationValid(center,null),Is.True);
            Assert.That(module.IsRaycastLocationValid(corner,null),Is.False);
            Assert.That(JsonUtility.ToJson(Game.Prefs.placement),Is.EqualTo(snapshot));
        }
    }

    [UnityTest]
    public IEnumerator SafeInsetsClampControlsAndCameraRotationTranslatesAim()
    {
        Stage("river",false);
        yield return SceneManager.LoadSceneAsync("LongRiver");
        yield return StageReady("river");
        var game=Game;
        var view=Object.FindAnyObjectByType<ChronicleScene>().view;
        var safe=game.UI.Safe;
        safe.anchorMin=new Vector2(.085f,.045f);
        safe.anchorMax=new Vector2(.96f,.95f);
        game.Prefs.placement.Move("Move",Vector2.zero);
        game.Prefs.placement.Move("Attack",Vector2.right);
        game.Prefs.placement.Adjust("Attack",1.5f,.8f);
        // Two previously reachable locations can coincide after a cutout or aspect change.
        game.Prefs.placement.Move("Dodge",Vector2.right);
        var saved=JsonUtility.ToJson(game.Prefs.placement);
        game.StageUnderTest.DrawHud();
        Canvas.ForceUpdateCanvases();
        game.UI.Fit();
        var bounds=new Vector3[4];safe.GetWorldCorners(bounds);
        var corners=new Vector3[4];
        foreach(var pad in game.UI.Body.GetComponentsInChildren<FingerControl>())
        {
            ((RectTransform)pad.transform).GetWorldCorners(corners);
            Assert.That(corners[0].x,Is.GreaterThanOrEqualTo(bounds[0].x-1));
            Assert.That(corners[0].y,Is.GreaterThanOrEqualTo(bounds[0].y-1));
            Assert.That(corners[2].x,Is.LessThanOrEqualTo(bounds[2].x+1));
            Assert.That(corners[2].y,Is.LessThanOrEqualTo(bounds[2].y+1));
        }
        var pads=game.UI.Body.GetComponentsInChildren<FingerControl>();
        for(int i=1;i<pads.Length;i++)
        for(int j=0;j<i;j++)
        {
            var a=(RectTransform)pads[i].transform;
            var b=(RectTransform)pads[j].transform;
            float reach=(a.rect.width*a.lossyScale.x+b.rect.width*b.lossyScale.x)*.5f;
            Assert.That(Vector2.Distance(a.position,b.position),Is.GreaterThanOrEqualTo(reach-.05f));
        }
        Assert.That(JsonUtility.ToJson(game.Prefs.placement),Is.EqualTo(saved));
        var stick=game.UI.Body.Find("Actions/Attack").GetComponent<FingerControl>();
        var pointer=new PointerEventData(EventSystem.current){pointerId=67,position=Pad("Attack")};
        stick.OnPointerDown(pointer);
        var rect=(RectTransform)stick.transform;
        pointer.position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(Vector2.right*rect.rect.width*.4f));
        var rotation=view.transform.rotation;
        view.transform.rotation=Quaternion.Euler(0,0,90);
        stick.OnDrag(pointer);
        Assert.That(game.Input.Fire,Is.True);
        Assert.That(Vector2.Dot(game.Input.Aim,Vector2.up),Is.GreaterThan(.999f));
        stick.gameObject.SetActive(false);
        Assert.That(game.Input.Fire,Is.False);
        Assert.That(stick.knob.anchoredPosition,Is.EqualTo(Vector2.zero));
        view.transform.rotation=rotation;
    }

    [UnityTest]
    public IEnumerator ShootingStickRemembersAimAndReleaseAddsNoShot()
    {
        Stage("bayan",false);
        yield return SceneManager.LoadSceneAsync("BurningBayan");
        yield return StageReady("bayan");
        var run=Game.StageUnderTest;
        var input=Game.Input;
        int releases=0;
        Vector2 velocity=Vector2.zero;
        run.Juan.Art.Marker+=(marker,frame)=>{
            if(marker!="release_shot")return;
            releases++;
            velocity=run.Bolts.BoltsUnderTest.Last(b=>b.player && b.live).v;
        };
        input.Down("Move",1);input.Drag("Move",1,Vector2.left);
        yield return new WaitForFixedUpdate();
        Assert.That(input.Down("Attack",1),Is.False);
        input.Down("Attack",2);input.Drag("Attack",2,Vector2.right*.08f);
        Assert.That(input.Fire,Is.False);
        input.Up("Attack",2);
        yield return Until(()=>releases==1,"One tap launches one bolt");
        Assert.That(velocity.x,Is.LessThan(0),"Initial tap follows Juan");
        yield return Until(()=>!run.Juan.Art.Clip.id.StartsWith("juan/shoot_"),"First shot recovers");
        input.Down("Attack",2);input.Drag("Attack",2,Vector2.right);
        Assert.That(input.Fire,Is.True);
        yield return Until(()=>releases>=3,"Held aim repeats at the weapon cadence");
        Assert.That(velocity.x,Is.GreaterThan(0),"Shooting right while moving left");
        input.Up("Attack",2);
        int stopped=releases;
        yield return new WaitForSeconds(.65f);
        Assert.That(releases,Is.EqualTo(stopped));
        input.Down("Attack",2);input.Drag("Attack",2,Vector2.down*.05f);input.Up("Attack",2);
        yield return Until(()=>releases==stopped+1,"Tap uses the last valid aim");
        Assert.That(velocity.x,Is.GreaterThan(0));
        input.Up("Move",1);
        input.Down("Attack",2);
        yield return Until(()=>input.Fire,"Stationary hold crosses the time threshold");
        input.Up("Attack",2,true);
        Assert.That(input.Fire,Is.False);
    }
}
