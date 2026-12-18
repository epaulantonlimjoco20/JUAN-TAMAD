using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AntingAnting
{
    public sealed partial class ChronicleGame : MonoBehaviour
    {
        static ChronicleGame current;
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        public static string TestSaveDirectory;
        public StageRun StageUnderTest => stage;
#endif
        static readonly string[] stageScenes = { "BurningBayan", "HauntedForest", "LongRiver", "Volcano" };
        public ChronicleInput Input { get; private set; }
        public Campaign Save { get; private set; }
        public Preferences Prefs { get; private set; }
        public Balance Balance { get; private set; }
        public ChronicleAudio Audio { get; private set; }
        public ChronicleUI UI { get; private set; }
        public bool Modal { get; private set; }
        public bool Busy => loading;
        internal bool CanReadComic => !loading && !Modal && !suspended && Input.Ready;
        MobileDisplay display;
        CampaignStore store;
        ChronicleScene scene;
        IslandMap map;
        StageRun stage;
        ComicReader comic;
        Exchange exchange;
        int spokenLine;
        string panel, loadoutStage, selection, resultStory, settingsReturn,replayStory;
        int shelfPage;
        Action cancelConfirmation;
        bool loading, suspended,backgrounded,unfocused,resumeRequired,retrying;
        bool useGlobalPreferences=true;
        bool waitingForSave, modalBeforeSave, audioPausedBeforeSave;
        float timeScaleBeforeSave;
        Context contextBeforeSave;
        Action afterSave;
        float nextModalInput;
#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void PlayFromOriginalTemplate()
        {
            if(SceneManager.GetActiveScene().path=="Assets/Scenes/SampleScene.unity")
                SceneManager.LoadSceneAsync("Bootstrap",LoadSceneMode.Single);
        }
#endif

        public static void Enter(ChronicleScene entry)
        {
            if (!current)
            {
                var host = new GameObject("Anting-Anting Chronicles");
                DontDestroyOnLoad(host);
                current = host.AddComponent<ChronicleGame>();
                current.Initialize(entry);
            }
            current.Open(entry);
        }

        void Initialize(ChronicleScene entry)
        {
            string directory=Application.persistentDataPath;
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
            directory=TestSaveDirectory??directory;
            useGlobalPreferences=TestSaveDirectory==null;
#endif
            store = new CampaignStore(directory);
            Save = store.Load();
            Prefs=Save?.settings ?? new Preferences();
            if(useGlobalPreferences && Save==null && PlayerPrefs.HasKey("chronicles.settings"))
            {
                try{JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString("chronicles.settings"),Prefs);}
                catch(ArgumentException){Prefs=new Preferences();}
            }
            Prefs.controlSize = Mathf.Clamp(Prefs.controlSize, Preferences.MinControlSize, Preferences.MaxControlSize);
            Prefs.controlOpacity = Mathf.Clamp(Prefs.controlOpacity, Preferences.MinControlOpacity, Preferences.MaxControlOpacity);
            Prefs.placement ??= new ControlPlacement();
            Prefs.placement.Ensure(Prefs.controlSize, Prefs.controlOpacity);
            Balance = JsonUtility.FromJson<Balance>(entry.tuning.text);
            Illustrations.Open();
            Input = new ChronicleInput(entry.controls,Balance.aimHoldSeconds,Balance.aimDeadZone);
            Audio = new ChronicleAudio(gameObject, Prefs);
            display = new MobileDisplay();
            UI = new ChronicleUI(transform, Input, Prefs, display);
            UI.OnTap=Audio.Tap;
            Time.fixedDeltaTime = 1f / 60;
            if(Application.platform==RuntimePlatform.Android)
            {
                Screen.autorotateToPortrait=Screen.autorotateToPortraitUpsideDown=false;
                Screen.autorotateToLandscapeLeft=Screen.autorotateToLandscapeRight=true;
                Screen.orientation=ScreenOrientation.AutoRotation;
            }
            ApplySettings();
            StartCoroutine(AfterPhysics());
        }

        void ApplySettings()
        {
            Application.targetFrameRate = Prefs.lowFrameRate ? 30 : 60;
            Audio.SetVolume();
        }

        void Open(ChronicleScene entry)
        {
            scene = entry;
            UI.InComicScene = entry.location is "comic" or "ending";
            loading = false;
            panel = "";
            Modal = false;
            Time.timeScale = 1;
            AudioListener.pause = false;
            switch (entry.location)
            {
                case "bootstrap": Go("MainMenu"); return;
                case "menu":
                    Audio.StartAmbience(entry.location);
                    MainMenu();
                    break;
                case "map":
                    if (Save == null || Save.pendingStory != "") { ContinueGame(); return; }
                    Input.Set(Context.Map);
                    map = new IslandMap(this, entry);
                    Audio.Map(Save.mapState);
                    break;
                case "comic": case "ending":
                    resumeRequired=false;
                    if(replayStory!=null)
                    {
                        Input.Set(Context.Comic);
                        comic=new ComicReader(this,replayStory,()=>{ replayStory=null; Go("MainMenu"); });
                        break;
                    }
                    if (Save == null || string.IsNullOrEmpty(Save.pendingStory)) { ContinueGame(); return; }
                    Input.Set(Context.Comic);
                    string story = Save.pendingStory;
                    comic = new ComicReader(this, story, () => StoryFinished(story));
                    break;
                case "results": Audio.Map(5); Results(); break;
                default:
                    if (Save == null || Save.attempt != entry.location || Save.pendingStory != "") { ContinueGame(); return; }
                    Input.Set(Context.Stage);
                    stage = new StageRun(this, entry, retrying);
                    Audio.StartAmbience(entry.location);
                    retrying=false;
                    break;
            }
            UI.RevealScene();
            if ((suspended || resumeRequired) && (stage != null || map != null)) Pause();
        }

        void Go(string name)
        {
            if (loading) return;
            if (name != "Comic") replayStory=null;
            loading = true;
            Modal = true;
            Input.Set(Context.Menu);
            comic?.Dispose();
            comic = null;
            exchange=null;
            stage = null;
            map = null;
            Audio.Stop();
            UI.Reset();
            if (scene) scene.gameObject.SetActive(false);
            Time.timeScale = 0;
            Illustrations.ClearScene();
            DrawLoading(name);
            StartCoroutine(Load(name));
        }

        IEnumerator Load(string name)
        {
            yield return null;
            SceneManager.LoadSceneAsync(name, LoadSceneMode.Single);
        }

        void Update()
        {
            if (Input == null) return;
            Audio.Tick();
            display.Tick();
            UI.Tick(Time.unscaledDeltaTime);
            if (loading || suspended) return;
            Input.Sample();
            if(waitingForSave)
            {
                if(Input.Take("Pause"))RetrySave();
                return;
            }
            if (Input.Take("Pause") && comic==null)
            {
                if (panel=="dialogue") Pause();
                else if (Modal || panel != "") Back(); else Pause();
                return;
            }
            if(panel=="dialogue")
            {
                if(Input.Take("Interact"))AdvanceDialogue(false);
                return;
            }
            if (Modal) return;
            if (map != null) map.Tick(Time.deltaTime);
            if (comic != null)
            {
                comic.Tick();
                if (Input.Take("Interact")) comic.Advance();
            }
        }
        void FixedUpdate() { if (!loading && !Modal) stage?.Step(Time.fixedDeltaTime); }
        IEnumerator AfterPhysics()
        {
            var endOfStep=new WaitForFixedUpdate();
            while(true)
            {
                yield return endOfStep;
                if(!loading && !Modal)stage?.ResolveContacts();
            }
        }
        void LateUpdate()
        {
            if(loading)return;
            map?.FrameView(Modal?0:Time.deltaTime);
            if(!Modal)stage?.FrameCamera(Time.deltaTime);
            else stage?.RefreshBackdrop();
        }

        public bool Persist(Action onSaved=null)
        {
            if(waitingForSave)return false;
            if(Save==null || store.Save(Save))
            {
                onSaved?.Invoke();
                return true;
            }
            // Keep this exact transition and the in-memory pickup/ending until storage is writable.
            waitingForSave=true;afterSave=onSaved;
            modalBeforeSave=Modal;audioPausedBeforeSave=AudioListener.pause;
            timeScaleBeforeSave=Time.timeScale;contextBeforeSave=Input.Context;
            Modal=true;stage?.Juan.ClearCommands();Input.Set(Context.Menu);
            Time.timeScale=0;AudioListener.pause=true;comic?.CancelGesture();
            UI.SaveProblem(store.Notice,RetrySave);
            return false;
        }
        void RetrySave()
        {
            if(!waitingForSave || suspended || !Input.Ready)return;
            if(!store.Save(Save)){UI.SaveProblem(store.Notice,RetrySave);return;}
            var continuation=afterSave;
            bool pauseOnReturn=resumeRequired;
            waitingForSave=false;afterSave=null;
            UI.CloseSaveProblem();Input.Set(contextBeforeSave);
            Modal=modalBeforeSave;Time.timeScale=timeScaleBeforeSave;AudioListener.pause=audioPausedBeforeSave;
            continuation?.Invoke();
            if(pauseOnReturn && !loading && !Modal)Pause();
        }
        void Freeze(string id)
        {
            panel = id;
            Modal = true;
            stage?.Juan.ClearCommands();
            Input.Set(Context.Menu);
            Time.timeScale = 0;
            AudioListener.pause = true;
            UI.Reset();
        }
        public void Pause()
        {
            if (waitingForSave || loading || (Modal && panel!="dialogue") || (map == null && stage == null)) return;
            Audio.PauseDialogue();
            DrawPause();
        }
        void Resume()
        {
            if (loading || suspended) return;
            resumeRequired=false;
            if(exchange!=null){DrawDialogue();return;}
            Modal = false;
            panel = "";
            Time.timeScale = 1;
            AudioListener.pause = false;
            Input.Set(stage != null ? Context.Stage : map != null ? Context.Map : Context.Comic);
            if (stage != null) stage.DrawHud();
            else if (map != null) map.DrawHud();
        }
        public void Speak(string id)
        {
            if(loading || Modal || stage==null || Save.heard.Contains(id))return;
            exchange=Array.Find(Illustrations.Dialogue.exchanges,story=>story.id==id);
            if(exchange==null)throw new InvalidOperationException("Missing encounter dialogue "+id);
            spokenLine=0;
            stage.FrameCamera(0,true);
            DrawDialogue();
        }
        static void Portrait(RectTransform page,string speaker,string line)
        {
            int cell;
            switch(speaker)
            {
                case "Juan":cell=line.Contains("?") || line.Contains("!") ? 1 : 0;break;
                case "Tikbalang":cell=2;break;
                case "Voice":
                case "Kapre":cell=3;break;
                case "Bakunawa":cell=4;break;
                case "Mangkukulam":cell=5;break;
                default:return; // Narration has no visible speaker.
            }
            var atlas=Resources.Load<Texture2D>("Chronicles/DialogueCast");
            if(!atlas)return;
            // Put the waist behind the panel. Mirror right-facing artwork towards the text.
            var bust=ChronicleUI.At(page,"Speaking character",new Vector2(.5f,0),214,415,520f*atlas.width*2/(atlas.height*3),520);
            var image=bust.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            image.raycastTarget=false;
            image.texture=atlas;
            bool flip=cell!=2 && cell!=4;
            image.uvRect=new Rect((cell%3+(flip?1:0))/3f,cell<3?.5f:0f,flip?-1f/3f:1f/3f,.5f);
            if(speaker=="Voice")image.color=new Color(.08f,.06f,.14f);
        }
        void DrawDialogue()
        {
            Freeze("dialogue");
            Audio.Dialogue(exchange.id,spokenLine);
            Input.Set(Context.Comic);
            var line=exchange.lines[spokenLine];
            var page=UI.Page();
            Portrait(page,line.speaker,line.text);
            var center=Vector2.one*.5f;
            var ink=new Color32(68,39,41,255);
            var box=ChronicleUI.At(page,"Encounter dialogue",new Vector2(.5f,0),0,136,948,234);
            ChronicleUI.Background(box,ink,true);
            ChronicleUI.Background(ChronicleUI.At(box,"Gold trim",center,0,0,940,226),new Color32(210,144,64,255));
            ChronicleUI.Background(ChronicleUI.At(box,"Parchment",center,0,0,932,218),new Color32(255,239,192,255));
            var tab=ChronicleUI.At(box,"Speaker backing",Vector2.up,124,9,324,68);
            ChronicleUI.Skin(tab,"plum_nameplate_blank");
            UI.Label(ChronicleUI.At(tab,"Speaker",center,0,0,272,48),line.speaker,28,ChronicleUI.Paper,display:true);
            var speech=UI.Label(ChronicleUI.At(box,"Speech",center,0,31,842,96),
                line.text,32,ink,TextAnchor.MiddleLeft);
            speech.resizeTextMinSize=23;speech.resizeTextMaxSize=32;speech.resizeTextForBestFit=true;
            UI.Button(box,"Next",339,-63,194,74,()=>AdvanceDialogue(false),true).Select();
            UI.Button(box,"Skip",136,-63,169,74,()=>Confirm("Skip story?", "Continue past this conversation?",
                "Skip story", DrawDialogue, () => { panel = "dialogue"; AdvanceDialogue(true); }));
            UI.Button(box,"Pause",-339,-63,194,74,Pause);
        }
        void AdvanceDialogue(bool skip)
        {
            if(exchange==null || panel!="dialogue" || !Input.Ready || suspended)return;
            if(!skip && ++spokenLine<exchange.lines.Length){DrawDialogue();return;}
            Audio.EndDialogue();
            Campaign.Add(Save.heard,exchange.id);exchange=null;Persist(Resume);
        }
        void NewGame()
        {
            if (loading) return;
            int seed=Guid.NewGuid().GetHashCode();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var args=Environment.GetCommandLineArgs();
            int flag=Array.IndexOf(args,"-chroniclesSeed");
            if(flag>=0 && flag+1<args.Length && int.TryParse(args[flag+1],out int requested))
                seed=requested;
#endif
            Save = Campaign.New(seed,Prefs);
            Persist(ContinueGame);
        }
        void ContinueGame()
        {
            if (Save == null) { Go("MainMenu"); return; }
            if (Save.pendingEnding != "") Go("Ending");
            else if (Save.pendingStory != "") Go("Comic");
            else if (Save.attempt != "") Go(stageScenes[Campaign.Index(Save.attempt)]);
            else Go("Overworld");
        }
        public void StartStory(string story)
        {
            if (loading) return;
            Save.pendingStory = story;
            Save.storyPanel = 0;
            Persist(ContinueGame);
        }
        public int StoryCursor(string story) => replayStory==null && Save?.pendingStory==story?Save.storyPanel:0;
        public void SaveStoryCursor(string story,int page,Action draw)
        {
            if (replayStory!=null || Save?.pendingStory!=story) { draw(); return; }
            Save.storyPanel=page;
            Persist(draw);
        }
        void StoryFinished(string story)
        {
            if (loading || Save.pendingStory != story) return;
            Save.FinishStory(story);
            if (story == "good" || story == "bad") Persist(()=>{resultStory=story;Go("Results");});
            else Persist(ContinueGame);
        }
        public void Loadout(string id)
        {
            if (loading || !Save.unlockedStages.Contains(id)) return;
            loadoutStage = id; selection = Save.equipped; DrawLoadout();
        }
        public void Win(string id)
        {
            if (loading || Save.attempt != id) return;
            bool firstClear = !Save.clears.Contains(id);
            Save.Win(id);
            Audio.PlayOutcome(true);
            Freeze("stageclear");
            Persist(() => StageClear(id, firstClear));
        }
        void LeaveStage()
        {
            if (loading) return;
            Save.returnNode = Save.attempt; Save.attempt = ""; Save.checkpoint = "start";
            Persist(()=>Go("Overworld"));
        }
        void OnApplicationPause(bool value) { backgrounded=value;Suspend(backgrounded || unfocused); }
        void OnApplicationFocus(bool value) { unfocused=!value;Suspend(backgrounded || unfocused); }
        void Suspend(bool value)
        {
            if(suspended==value)return;
            suspended=value;
            display?.SetActive(!value);
            if (Input == null) return;
            Input.Clear();
            comic?.CancelGesture();
            if (!value) return;
            resumeRequired=loading || map!=null || stage!=null;
            if (panel == "settings" || panel == "controls") PersistPreferences();
            Pause(); Persist(); nextModalInput=Time.unscaledTime+.16f;
        }
        void OnDestroy()
        {
            if(current!=this)return;
            display?.Dispose();
            comic?.Dispose(); Input?.Dispose(); Illustrations.Close(); ChronicleUI.ReleaseArtwork();
            AudioListener.pause=false; Time.timeScale=1; current=null;
        }
    }
}
