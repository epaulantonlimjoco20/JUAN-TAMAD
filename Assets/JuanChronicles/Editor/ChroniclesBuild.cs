using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AntingAnting.Editor
{
    public static class ChroniclesBuild
    {
        const string SceneFolder = "Assets/JuanChronicles/Scenes/";
        const string BootstrapScene = SceneFolder + "Bootstrap.unity";
        static readonly string[] names = { "Bootstrap","MainMenu","Comic","Overworld","BurningBayan","HauntedForest","LongRiver","Volcano","Ending","Results" };

        [InitializeOnLoadMethod]
        static void OpenStartupSceneAfterLoad()
        {
            if (!Application.isBatchMode)
                EditorApplication.delayCall += OpenStartupScene;
        }

        static void OpenStartupScene()
        {
            const string checkedStartupScene = "AntingAnting.CheckedStartupScene";
            if (EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(checkedStartupScene, false))
                return;

            SessionState.SetBool(checkedStartupScene, true);
            var scene = SceneManager.GetActiveScene();
            if (SceneManager.sceneCount == 1 && scene.IsValid() && !scene.isDirty && string.IsNullOrEmpty(scene.path))
                EditorSceneManager.OpenScene(BootstrapScene);
        }

        [MenuItem("Juan Tamad/Validate campaign")]
        public static void Validate()
        {
            var errors = new List<string>();
            void Capture(string message,string stack,LogType severity)
            {
                if(severity==LogType.Error || severity==LogType.Exception || severity==LogType.Assert)errors.Add(message);
            }
            Application.logMessageReceived+=Capture;
            try { ValidateAssets(errors); }
            finally { Application.logMessageReceived-=Capture; }
        }

        static void ValidateAssets(List<string> errors)
        {
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (enabled.Length < names.Length || enabled[0] != BootstrapScene) errors.Add("Bootstrap must be first in the build.");
            foreach (string name in names)
            {
                string path = SceneFolder+name+".unity";
                if (!enabled.Contains(path)) errors.Add("Scene absent from build settings: "+name);
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    var entry = roots.SelectMany(r => r.GetComponentsInChildren<ChronicleScene>(true)).Single();
                    if (!entry.view || !entry.view.orthographic || !entry.controls || !entry.tuning) errors.Add(name+" has an unassigned scene service.");
                    if (roots.Sum(r => r.GetComponentsInChildren<AudioListener>(true).Length) != 1) errors.Add(name+" listener count");
                    foreach (var t in roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)))
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0) errors.Add(name+"/"+t.name+" missing script");
                    if (Campaign.Index(entry.location)>=0)
                    {
                        if (!entry.stageData || !entry.playerPrefab || !entry.enemyPrefab || !entry.surface) errors.Add(name+" has an unassigned stage asset.");
                        else
                        {
                            var config=JsonUtility.FromJson<StageInfo>(entry.stageData.text);
                            if(config.id!=entry.location)errors.Add(name+" stable ID mismatch");
                            var body=entry.playerPrefab.GetComponent<Rigidbody2D>();
                            var playerHitbox=entry.playerPrefab.GetComponent<CapsuleCollider2D>();
                            var enemyHitbox=entry.enemyPrefab.GetComponent<CapsuleCollider2D>();
                            if(!body || body.bodyType!=RigidbodyType2D.Dynamic || !playerHitbox || playerHitbox.isTrigger ||
                               entry.playerPrefab.gameObject.layer!=StageRun.PlayerLayer)errors.Add(name+" Juan physics prefab");
                            if(!enemyHitbox || !enemyHitbox.isTrigger || entry.enemyPrefab.gameObject.layer!=StageRun.EnemyLayer)
                                errors.Add(name+" enemy physics prefab");
                            var art=entry.panorama;
                            if(!art || !art.plate || !art.plate.sharedMaterial || ShaderUtil.ShaderHasError(art.plate.sharedMaterial.shader) || !art.plate.sprite || art.plate.sprite.texture.width!=4096 ||
                                art.pages.Length!=3 || art.pages.Any(p=>!p || p.width!=2048 || p.height!=art.plate.sprite.texture.height*3))
                                errors.Add(name+" panorama or animation atlas dimensions");
                            if(config.id=="river")
                            {
                                if(!entry.deck || !entry.canoe || !entry.canoe.sprite || entry.ground)
                                    errors.Add("River canoe and rim support");
                            }
                            else if(!entry.ground || !entry.groundTile || entry.ground.isTrigger ||
                                entry.ground.gameObject.layer!=StageRun.WorldLayer ||
                                Mathf.Abs(entry.ground.bounds.max.y)>.001f || Mathf.Abs(entry.ground.bounds.size.x-config.length)>.01f)
                                errors.Add(name+" continuous terrain and collision");
                        }
                    }
                    if(entry.location=="map" && (!entry.mapPlate || !entry.mapPlate.sprite))errors.Add("Overworld plate");
                    foreach(var renderer in roots.SelectMany(r=>r.GetComponentsInChildren<SpriteRenderer>(true)))
                        if(!renderer.sprite || !renderer.sharedMaterial)errors.Add(name+"/"+renderer.name+" artwork reference");
                }
                finally { if (opened) EditorSceneManager.ClosePreviewScene(scene); }
            }
            var ink=Resources.Load<Material>("Chronicles/Komiks");
            if(!ink || !ink.shader || ink.shader.name.Contains("Error")) errors.Add("Komiks sprite material");
            var burn=Resources.Load<Material>("Chronicles/BurningInk");
            if(!burn || !burn.shader || burn.shader.name!="Anting Anting/Burning Ink" || ShaderUtil.ShaderHasError(burn.shader))
                errors.Add("Burning ink shader");
            var scenery=Resources.Load<Material>("Chronicles/Scenery");
            if(!scenery || !scenery.shader || scenery.shader.name!="Anting Anting/Scenery" || ShaderUtil.ShaderHasError(scenery.shader))
                errors.Add("Scenery shader");
            foreach (string typeface in new[] { "DynaPuff-SemiBold", "Carlito-Regular", "Carlito-Bold", "Fredoka-SemiBold" })
            {
                var font = Resources.Load<Font>("Chronicles/Typography/" + typeface);
                if (!font || !font.HasCharacter('\u00f1') || !font.HasCharacter('\u2019'))
                    errors.Add("Missing typeface or required punctuation in " + typeface);
            }
            var book=JsonUtility.FromJson<Book>(Resources.Load<TextAsset>("Chronicles/Library").text);
            var conversations=JsonUtility.FromJson<DialogueBook>(Resources.Load<TextAsset>("Chronicles/Dialogue").text);
            if(conversations.exchanges.Length!=12 || conversations.exchanges.Select(x=>x.id).Distinct().Count()!=12 ||
                conversations.exchanges.Any(x=>x.lines.Length==0 || x.lines.Any(l=>string.IsNullOrWhiteSpace(l.speaker) || string.IsNullOrWhiteSpace(l.text))))
                errors.Add("Missing or incomplete encounter dialogue");
            foreach(var story in book.stories)
            {
                if(story.panels!=story.pages*6)errors.Add(story.id+" comic panel count");
                for(int i=0;i<story.pages;i++)
                    if(!AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/JuanChronicles/Resources/Chronicles/Comics/{story.id}{i}.png"))
                        errors.Add(story.id+" missing comic page "+i);
            }
            foreach(string cue in new[]{"jump","shot","shield","blast","hurt","key","splash"})
                if(!Resources.Load<AudioClip>("Chronicles/Feedback/"+cue))errors.Add("Missing audio cue "+cue);
            var combatCues=new List<string>(Campaign.Stages);
            combatCues.AddRange(new[]{"snap0","snap1","snap2","evade","flame","guard","impact","piercing","slam","swipe","thud"});
            for(int index=0;index<15;index++){combatCues.Add("cry"+index);combatCues.Add("rush"+index);}
            foreach(string cue in combatCues)
                if(!Resources.Load<AudioClip>("Chronicles/Combat/"+cue))errors.Add("Missing combat cue "+cue);
            foreach(string song in new[]{"call","juan","quiet","ops","magic","wind","wild","pathfinder","hour-of-the-witch",
                "path-through-the-mountains","born-of-the-sky","sentinel","uprising","goliath","the-great-sea","incantation","monomyth-the-fury"})
                if(!Resources.Load<AudioClip>("Chronicles/Score/"+song))errors.Add("Missing score cue "+song);
            var dimensions=new Dictionary<string,Vector2Int>();
            foreach(var c in book.clips)
                foreach(var f in c.frames)
                {
                    if(!dimensions.TryGetValue(f.tex,out var size))
                    {
                        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/JuanChronicles/Resources/Chronicles/"+f.tex+".png");
                        if(!tex) { errors.Add("Missing texture "+f.tex); continue; }
                        dimensions[f.tex]=size=new Vector2Int(tex.width,tex.height);
                    }
                    if(f.x<0 || f.y<0 || f.x+f.w>size.x || f.y+f.h>size.y || f.duration<=0) errors.Add(c.id+" invalid imported rectangle or hold");
                }
            if(errors.Count>0) throw new BuildFailedException(string.Join("\n",errors.Distinct()));
            Debug.Log($"Chronicles validation passed: {names.Length} scenes, {book.clips.Length} clips, {dimensions.Count} packed textures.");
        }

        [MenuItem("Juan Tamad/Build Android APK")]
        public static void AndroidApk()
        {
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK & NDK Tools and OpenJDK for this Editor in Unity Hub.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
            {
                if(Application.isBatchMode)
                    throw new BuildFailedException("Launch the Editor with -buildTarget Android for the APK build.");
                if(!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android,BuildTarget.Android))
                    throw new BuildFailedException("Could not activate the Android build target.");
            }
            Validate();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
            string apk="Builds/Android/JuanTamad.apk";
            Directory.CreateDirectory(Path.GetDirectoryName(apk));
            bool previousSigning=PlayerSettings.Android.useCustomKeystore;
            bool previousBundle=EditorUserBuildSettings.buildAppBundle;
            BuildReport report;
            try
            {
                PlayerSettings.Android.useCustomKeystore=false;
                EditorUserBuildSettings.buildAppBundle=false;
                report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                    locationPathName=apk,target=BuildTarget.Android,options=BuildOptions.Development
                });
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore=previousSigning;
                EditorUserBuildSettings.buildAppBundle=previousBundle;
            }
            if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException(report.summary.result.ToString());
            Debug.Log("Built "+Path.GetFullPath(apk)+" ("+report.summary.totalSize+" bytes).");
        }
    }
}
