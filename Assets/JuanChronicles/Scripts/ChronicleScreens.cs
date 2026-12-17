using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace AntingAnting
{
    public sealed partial class ChronicleGame
    {
        static readonly Vector2 Center = Vector2.one * .5f;
        string selectedControl = "Move";
        ControlPlacement draftPlacement;

        void Back()
        {
            if (Time.unscaledTime < nextModalInput) return;
            switch (panel)
            {
                case "mix": CloseAudioMix(); break;
                case "settings": CloseSettings(); break;
                case "controls": EnterSettings(); break;
                case "confirm": cancelConfirmation?.Invoke(); break;
                case "story": MainMenu(); break;
                case "storybook": StoryMode(); break;
                case "pause":
                case "loadout":
                case "keys": Resume(); break;
                case "credits":
                    if (scene.location == "results") Results();
                    else MainMenu();
                    break;
                case "stageclear": ContinueGame(); break;
                case "results": Go("Overworld"); break;
                case "defeat": ConfirmMainMenu(Fail); break;
            }
        }

        RectTransform Porch()
        {
            UI.Reset();
            ChronicleUI.Background(UI.Body, ChronicleUI.Ink);
            var page = UI.Page();
            UI.Picture(ChronicleUI.Rect(page, "Porch illustration", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), "Design/porch");
            return page;
        }

        void MainMenu()
        {
            resumeRequired = false;
            panel = "menu";
            Modal = true;
            Input.Set(Context.Menu);
            var page = Porch();
            var title = ChronicleUI.At(page, "Juan Tamad title", Center, -353, 189, 479, 259);
            UI.Heading(title, "Juan", 88, 0, 67, 470, 112, outlined: true);
            UI.Heading(title, "Tamad", 102, 0, -18, 470, 127, outlined: true);
            var subtitle = UI.Label(ChronicleUI.At(title, "Subtitle", Center, 0, -99, 466, 47),
                "The Anting-Anting Chronicles", 28, ChronicleUI.Paper, strong: true);
            ChronicleUI.OutlineText(subtitle);
            UI.Button(page, "Play", -352, -34, 425, 109, StoryMode, true, captionSize: 58);
            UI.Button(page, "Settings", -352, -151, 353, 77, () => Settings("menu"), captionSize: 40);
            UI.Button(page, "Credits", -352, -243, 353, 77, Credits, captionSize: 40);
        }

        void StoryMode()
        {
            panel = "story";
            var page = Porch();
            UI.Heading(page, "Story\nMode", 78, -352, 219, 455, 194, outlined: true);
            if (Save != null)
            {
                string caption=JourneyCaption();
                Text journey;
                if (caption == PedroCaption)
                {
                    journey = UI.Label(ChronicleUI.At(page, "Journey caption", Center, -352, 70, 488, 47),
                        caption, 28, ChronicleUI.Paper, strong: true);
                }
                else if (caption == ForestCaption)
                {
                    var plaque=ChronicleUI.At(page,"Journey plaque",Center,-352,71,550,54);
                    ChronicleUI.Skin(plaque,"plum_nameplate_blank");
                    journey=UI.Label(ChronicleUI.At(plaque,"Journey caption",Center,0,0,494,42),
                        caption,29,ChronicleUI.Paper,strong:true);
                }
                else journey=UI.Line(page,caption,24,-352,70,488,43,ChronicleUI.Paper);
                if (journey.text == BayanCaption)
                    journey.font = Resources.Load<Font>("Chronicles/Typography/Fredoka-SemiBold");
                ChronicleUI.OutlineText(journey);
                UI.Button(page, "Continue", -352, -4, 403, 88, ContinueGame, true, captionSize: 46);
            }
            UI.Button(page, "New game", -352, -100, 351, 70, () =>
            {
                if (Save != null || store.HasSaveFiles) ConfirmNew();
                else NewGame();
            }, Save == null, captionSize: 38);
            if (Save != null)
                UI.Button(page, "Storybook", -352, -182, 351, 62, () => { shelfPage = 0; Storybook(); });
            UI.Button(page, "Back", -352, -262, 240, 60, MainMenu);
            if (!string.IsNullOrEmpty(store.Notice))
            {
                var notice = ChronicleUI.At(page, "Save status", Center, 326, -295, 520, 77);
                ChronicleUI.Skin(notice, "plum_nameplate_blank");
                UI.Line(notice, store.Notice, 17, 0, 0, 455, 65, ChronicleUI.Paper);
            }
        }

        const string PedroCaption = "Help Juan bring Pedro home";
        const string ForestCaption = "Guide Juan through the haunted forest.";
        const string BayanCaption = "Help Juan defend his bayan";

        string JourneyCaption()
        {
            if (Save.pendingStory != "") return "Continue Juan’s story";
            if (Save.endings.Count > 0 && Save.attempt == "") return "Revisit Juan’s island";
            if (!Save.medallion) return "Help Juan gather food and firewood";
            var stageId = Save.attempt != "" ? Save.attempt : Save.unlockedStages[Save.unlockedStages.Count - 1];
            return stageId switch
            {
                "forest" => ForestCaption,
                "river" => PedroCaption,
                "mountain" => "Climb the mountain with Juan",
                _ => BayanCaption
            };
        }

        void Storybook()
        {
            panel = "storybook";
            Porch();
            var card = UI.Card("Storybook", 620, 505);
            string[] titles = { "Life in the bayan", "The medallion", "The empty house", "Beyond the roots", "The witness",
                "Before the mountain", "The Mangkukulam", "Juan Tanggol", "Juan Tamad" };
            var chapters=Illustrations.Book.stories;
            var reached=new List<int>();
            for(int i=0;i<chapters.Length;i++)
                if(Save.stories.Contains(chapters[i].id) || Save.pendingStory==chapters[i].id)reached.Add(i);
            shelfPage=Mathf.Clamp(shelfPage,0,Mathf.Max(0,(reached.Count-1)/4));
            for(int i=0;i<4 && shelfPage*4+i<reached.Count;i++)
            {
                int index=reached[shelfPage*4+i];
                string id=chapters[index].id;
                UI.Button(card,titles[index],0,111-i*62,385,54,()=>
                {
                    if(Save.pendingStory==id){ContinueGame();return;}
                    replayStory=id;Go("Comic");
                });
            }
            if (shelfPage > 0) UI.Button(card, "Previous", -157, -174, 157, 48, () => { shelfPage--; Storybook(); });
            UI.Button(card, "Back", 0, -174, 130, 48, StoryMode);
            if ((shelfPage + 1) * 4 < reached.Count)
                UI.Button(card, "More", 157, -174, 157, 48, () => { shelfPage++; Storybook(); });
        }

        void ConfirmNew() => Confirm("New game?", "Replace your current campaign and its collected keys?",
            "New game", StoryMode, NewGame);

        void Confirm(string title, string message, string action, Action cancel, Action accept)
        {
            panel = "confirm";
            cancelConfirmation = cancel;
            ModalBackdrop();
            var card = UI.Card(title, 580, 323);
            UI.Line(card, message, 23, 0, 8, 477, 91, ChronicleUI.Paper);
            UI.Button(card, "Cancel", -124, -89, 210, 56, cancel);
            UI.Button(card, action, 124, -89, 225, 56, accept, true);
        }

        void ModalBackdrop(bool fillMenuBackground = false)
        {
            if (stage != null || map != null) UI.Reset();
            else if (fillMenuBackground)
            {
                UI.Reset();
                UI.Backdrop("Design/porch");
            }
            else Porch();
        }

        void DrawPause()
        {
            UI.ClearEntrance();
            Freeze("pause");
            ModalBackdrop();
            PlayPauseCard(null,stage!=null);
        }

        RectTransform PlayPauseCard(RectTransform parent,bool combat)
        {
            var card = UI.Card("Paused",550,combat?487:385,parent);
            float y = combat ? 104 : 48;
            UI.Button(card, "Resume", 0, y, 340, 55, Resume, true);
            UI.Button(card, "Settings", 0, y - 65, 340, 54, () => Settings("pause"));
            if (combat)
            {
                UI.Button(card, "Restart stage", 0, -26, 340, 54, () =>
                    Confirm("Restart stage?", "Restart this stage from the beginning?", "Restart", DrawPause, RestartStage));
                UI.Button(card, "Return to map", 0, -91, 340, 54, () => ConfirmLeave(DrawPause));
                y = -91;
            }
            else y -= 65;
            UI.Button(card, "Main menu", 0, y - 65, 340, 54, () => ConfirmMainMenu(DrawPause));
            return card;
        }

        GameObject BuildLessonPause(RectTransform trail)
        {
            var card=PlayPauseCard(trail,true);
            card.localScale=Vector3.one*.55f;
            var overlay=card.parent.gameObject;
            var group=overlay.AddComponent<CanvasGroup>();
            group.blocksRaycasts=false;
            foreach(var button in overlay.GetComponentsInChildren<Button>())
            {
                button.onClick.RemoveAllListeners();
                button.enabled=false;
            }
            overlay.SetActive(false);
            return overlay;
        }

        void ConfirmMainMenu(Action cancel) =>
            Confirm("Main menu?", "Return to the main menu and keep saved progress?", "Main menu", cancel,
                () => Persist(() => Go("MainMenu")));

        void ConfirmLeave(Action cancel) =>
            Confirm("Leave stage?", "Return to the island and leave this attempt?", "Return to map", cancel, LeaveStage);


        void RestartStage()
        {
            Save.checkpoint = "start";
            Persist(ContinueGame);
        }

        void DrawLoadout()
        {
            Freeze("loadout");
            int stageIndex = Campaign.Index(loadoutStage);
            var card = UI.Card(Campaign.Names[stageIndex], 963, 548);
            var strip = UI.Picture(ChronicleUI.At(card, "Stage art", Center, 0, 128, 868, 96), "Postcards/" + loadoutStage);
            float fraction = Mathf.Min(1, (float)strip.texture.width / strip.texture.height * 96 / 868);
            strip.uvRect = new Rect(0, (1 - fraction) * .5f, 1, fraction);
            UI.Heading(card, "Equip one special", 22, 0, 59, 860, 36);
            for (int i = 0; i < Campaign.Abilities.Length; i++)
            {
                string id = Campaign.Abilities[i];
                bool unlocked = Save.specials.Contains(id);
                bool selected = id == selection;
                float x = -332 + i * 221;
                var tile = ChronicleUI.At(card, Campaign.AbilityNames[i], Center, x, -59, 209, 191);
                var frame = ChronicleUI.Skin(tile, "indigo_modal_blank");
                if (!unlocked) frame.color = new Color(.64f, .62f, .68f);
                if (selected) frame.color = new Color(1, .87f, .64f);
                var icon = ChronicleUI.Skin(ChronicleUI.At(tile, "Ability", Center, 0, 41, 78, 78), id);
                if (!unlocked) icon.color = new Color(.56f, .54f, .56f);
                UI.Label(ChronicleUI.At(tile, "Ability name", Center, 0, -12, 194, 30),
                    Campaign.AbilityNames[i], 17, ChronicleUI.Paper, display: true);
                UI.Line(tile, unlocked ? Campaign.AbilityEffects[i] : "Locked", 15, 0, -38, 180, 25, ChronicleUI.Paper);
                if (!unlocked || selected)
                    ChronicleUI.Skin(ChronicleUI.At(tile, "State", Center, 0, -67, 23, 23), unlocked ? "check" : "lock");
                if (unlocked)
                    UI.SelectableTile(frame, () => { selection = id; DrawLoadout(); });
            }
            UI.Button(card, "Back", -310, -209, 215, 55, Resume);
            UI.Button(card, "Enter stage", 248, -209, 324, 60, () =>
            {
                if (loading) return;
                Save.Begin(loadoutStage, selection);
                Persist(ContinueGame);
            }, true);
        }

        public void Fail()
        {
            Freeze("defeat");
            var card = UI.Card("Try again", 547, 392);
            UI.Line(card, Save.checkpoint == "boss" ? "Retry the boss encounter." : "Retry from your last safe checkpoint.",
                22, 0, 51, 477, 58, ChronicleUI.Paper);
            UI.Button(card, "Retry", 0, -14, 319, 57, () => { retrying = true; ContinueGame(); }, true);
            UI.Button(card, "Main menu", 0, -77, 319, 52, () => ConfirmMainMenu(Fail));
            UI.Button(card, "Return to map", 0, -136, 319, 48, () => ConfirmLeave(Fail));
        }

        void StageClear(string id, bool firstClear)
        {
            UI.Reset();
            int index = Campaign.Index(id);
            bool reward=firstClear && index<Campaign.Abilities.Length-1;
            var card = UI.Card("Stage clear",591,reward?330:266);
            UI.Heading(card,Campaign.Names[index],27,0,reward?42:12,500,40);
            if (reward)
            {
                ChronicleUI.Skin(ChronicleUI.At(card, "New ability", Center, -189, -18, 50, 50), Campaign.Abilities[index + 1]);
                UI.Line(card, "Ability unlocked  ·  " + Campaign.AbilityNames[index + 1], 23, 23, -18, 366, 46, ChronicleUI.Gold);
            }
            UI.Button(card,"Continue",0,reward?-100:-64,330,60,ContinueGame,true);
        }

        public void Collection()
        {
            if (Modal || loading || Save == null || map == null) return;
            Freeze("keys");
            var card = UI.Card("Keys", 535, 484);
            UI.IconButton(card, "Close keys", "close", Vector2.one, -38, -39, 47, Resume);
            for (int i = 0; i < Campaign.Stages.Length; i++)
            {
                bool found = Save.keys.Contains(Campaign.Stages[i]);
                var row = ChronicleUI.At(card, Campaign.Names[i], Center, 0, 122 - i * 53, 462, 45);
                ChronicleUI.Skin(row, "plum_nameplate_blank");
                bool hint=!found && Save.unlockedStages.Contains(Campaign.Stages[i]);
                UI.Label(ChronicleUI.At(row, "Stage", Center, -61, hint?9:0, 283, hint?23:37),
                    Campaign.Names[i], hint?17:20, ChronicleUI.Paper, TextAnchor.MiddleLeft, true);
                if(hint)UI.Label(ChronicleUI.At(row,"Clue",Center,-61,-10,283,20),
                    IslandRoads.Hint(i,Save.Site(Campaign.Stages[i])),15,ChronicleUI.Gold,TextAnchor.MiddleLeft);
                ChronicleUI.Skin(ChronicleUI.At(row, "State icon", Center, 94, 0, 22, 18), found ? "key" : "lock");
                UI.Line(row, found ? "Found" : "Not found", 15, 157, 0, 92, 31, ChronicleUI.Paper);
            }
            UI.Heading(card, $"{Save.keys.Count}/4 collected", 22, 0, -87, 440, 42);
            UI.Button(card, "Back", 0, -166, 249, 56, Resume);
        }

        void Results()
        {
            if (Save == null || Save.endings.Count == 0) { ContinueGame(); return; }
            panel = "results";
            Modal = true;
            Input.Set(Context.Menu);
            UI.Reset();
            bool good = (resultStory ?? Save.endings[Save.endings.Count - 1]) == "good";
            ChronicleUI.Background(UI.Body, good ? new Color32(37, 55, 59, 255) : new Color32(47, 27, 50, 255));
            var page = UI.Page();
            UI.Picture(ChronicleUI.At(page, "Ending illustration", Center, -309, 0, 662, 720), good ? "Design/good_ending" : "Design/bad_ending");
            var title = ChronicleUI.At(page, "Ending title", Center, 319, 216, 553, 98);
            ChronicleUI.Skin(title, "plum_nameplate_blank");
            UI.Heading(title, good ? "Juan Tanggol" : "Juan Tamad", 48, 0, 0, 480, 71);
            UI.Heading(page, good ? "Good ending" : "Bad ending", 25, 319, 135, 460, 40);
            UI.Button(page, "Credits", 319, 27, 360, 78, Credits, true);
            UI.Button(page, "Main menu", 319, -68, 360, 68, () => Go("MainMenu"));
            UI.Button(page, "Return to the island", 319, -157, 360, 58, () => Go("Overworld"));
        }

        void Credits()
        {
            panel = "credits";
            Modal = true;
            UI.Reset();
            ChronicleUI.Background(UI.Body, new Color32(17, 30, 49, 255));
            var page = UI.Page();
            UI.Picture(ChronicleUI.Rect(page, "Leaf frame", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), "Design/credits_frame");
            UI.Heading(page, "Credits", 74, 0, 259, 820, 100);
            UI.Line(page, "Developed by", 29, 0, 191, 620, 43, ChronicleUI.Paper);
            string[] names = { "Llewelyn Rocamora", "Nash Laurenti Abrenica", "Ezekel Paul Anton Limjoco" };
            for (int i = 0; i < names.Length; i++)
            {
                var plate = ChronicleUI.At(page, "Contributor", Center, 0, 116 - i * 104, 812, 83);
                ChronicleUI.Skin(plate, "plum_button_normal");
                UI.Label(ChronicleUI.Rect(plate, "Name", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-64, -10)),
                    names[i].ToUpperInvariant(), 35, ChronicleUI.Paper, strong: true);
            }
            UI.Line(page,"Music by Scott Buckley  |  CC BY 4.0  |  scottbuckley.com.au/library",19,0,-159,820,36,ChronicleUI.Paper);
            var back = UI.Button(page, scene.location == "results" ? "Back" : "Main menu", 0, -230, 475, 94, Back, true);
            back.gameObject.name = "Back";
        }

        void DrawLoading(string sceneName)
        {
            ChronicleUI.Background(UI.Body, new Color32(19, 26, 56, 255));
            var page = UI.Page();
            UI.Picture(ChronicleUI.Rect(page, "Forest frame", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), "Design/loading_frame");
            int index = Array.IndexOf(stageScenes, sceneName);
            string destination = index >= 0 ? Campaign.Names[index] : sceneName switch
            {
                "MainMenu" => "Main menu",
                "Overworld" => "World map",
                "Ending" => "Ending",
                "Results" => "Results",
                _ => "Story"
            };
            UI.Heading(page, destination, 61, 0, 21, 768, 166);
            UI.Line(page, "Loading…", 29, 0, -98, 410, 55, ChronicleUI.Paper);
        }

        void Settings(string from)
        {
            settingsReturn = from;
            EnterSettings();
        }

        void EnterSettings()
        {
            panel = "settings";
            Modal = true;
            ModalBackdrop();
            var card = UI.Card("Settings", 938, 604);
            var audio = ChronicleUI.At(card, "Audio", Center, -202, 3, 444, 334);
            var display = ChronicleUI.At(card, "Preferences", Center, 243, 3, 332, 334);
            SettingsHeading(audio, "Audio", 156);
            AudioRow(audio, "Music volume", Prefs.music, 87, value => { Prefs.music = value; Audio.SetVolume(); });
            AudioRow(audio, "Sound effects", Prefs.sfx, -15, value => Prefs.sfx = value);
            ToggleRow(audio, "Vibration", Prefs.vibration, -119, () =>
            {
                Prefs.vibration = !Prefs.vibration;
                Changed(EnterSettings);
            });

            SettingsHeading(display, "Display", 156);
            ToggleRow(display, "Reduced motion", Prefs.reducedMotion, 91, () =>
            {
                Prefs.reducedMotion = !Prefs.reducedMotion;
                Changed(EnterSettings);
            });
            UI.Label(ChronicleUI.At(display, "Frame rate label", Center, 0, 18, 304, 32), "Frame rate",
                25, ChronicleUI.Paper, TextAnchor.MiddleLeft);
            UI.Button(display, "30 FPS", -80, -30, 148, 48, () => SetFrameRate(true), Prefs.lowFrameRate);
            UI.Button(display, "60 FPS", 80, -30, 148, 48, () => SetFrameRate(false), !Prefs.lowFrameRate);
            ToggleRow(display, "Camera shake", !Prefs.disableCameraShake && !Prefs.reducedMotion, -119, () =>
            {
                Prefs.disableCameraShake = !Prefs.disableCameraShake;
                Changed(EnterSettings);
            }).interactable = !Prefs.reducedMotion;

            UI.Button(card,"Audio mix",15,-227,239,57,AudioMix,captionSize:24);
            UI.Button(card, "Controls", -255, -227, 255, 57, () => { BeginControlDraft(); DrawControls(false); });
            UI.Button(card, "Back", 271, -227, 193, 57, CloseSettings, true);
        }

        void AudioMix()
        {
            panel="mix";
            ModalBackdrop();
            var card=UI.Card("Audio mix",810,595);
            var column=ChronicleUI.At(card,"Levels",Center,0,0,560,380);
            AudioRow(column,"Music volume",Prefs.music,150,v=>{Prefs.music=v;Audio.SetVolume();});
            AudioRow(column,"Combat and effects",Prefs.sfx,63,v=>Prefs.sfx=v);
            AudioRow(column,"Ambience",Audio.EnvironmentLevel,-24,Audio.SetEnvironment);
            AudioRow(column,"Creatures",Audio.CreatureLevel,-111,Audio.SetCreatures);
            UI.Button(card,Audio.Reactions?"Reactions on":"Reactions off",-130,-216,257,56,
                ()=>{Audio.ToggleReactions();AudioMix();},Audio.Reactions,captionSize:23);
            UI.Button(card,"Back",148,-216,182,56,CloseAudioMix,true);
        }
        void CloseAudioMix()
        {
            PlayerPrefs.Save();
            EnterSettings();
        }

        void SetFrameRate(bool low)
        {
            Prefs.lowFrameRate = low;
            Changed(EnterSettings);
        }

        void SettingsHeading(RectTransform column, string name, float y)
        {
            UI.Label(ChronicleUI.At(column, name + " heading", Center, 0, y, column.sizeDelta.x - 24, 36),
                name, 26, ChronicleUI.Gold, TextAnchor.MiddleLeft, display: true);
            ChronicleUI.Background(ChronicleUI.At(column, "Rule", Center, 0, y - 23, column.sizeDelta.x - 24, 1),
                new Color32(167, 126, 90, 146));
        }

        void AudioRow(RectTransform column, string name, float value, float y, Action<float> accept)
        {
            float width = column.sizeDelta.x - 24;
            UI.Label(ChronicleUI.At(column, name + " label", Center, -56, y + 17, width - 112, 35),
                name, 25, ChronicleUI.Paper, TextAnchor.MiddleLeft);
            var number = UI.Label(ChronicleUI.At(column, name + " percentage", Center, width * .5f - 42, y + 17, 84, 35),
                "", 23, ChronicleUI.Gold, TextAnchor.MiddleRight, true);
            Percent(number, value);
            UI.Slider(column, name, 0, y - 16, width + 8, 0, 1, value, v =>
            {
                accept(v);
                Percent(number, v);
            });
        }

        Button ToggleRow(RectTransform column, string name, bool enabled, float y, Action action)
        {
            float width = column.sizeDelta.x - 24;
            UI.Label(ChronicleUI.At(column, name + " label", Center, -58, y, width - 116, 39),
                name, 25, ChronicleUI.Paper, TextAnchor.MiddleLeft);
            var toggle = UI.IconButton(column, name, enabled ? "toggle_on" : "toggle_off", Center, width * .5f - 54, y, 102, action);
            toggle.GetComponent<RectTransform>().sizeDelta = new Vector2(108, 54);
            toggle.targetGraphic.rectTransform.sizeDelta = new Vector2(103, 48);
            return toggle;
        }

        void DrawControls(bool customize)
        {
            panel = "controls";
            ModalBackdrop(fillMenuBackground: true);
            var card = UI.Card("Controls", 1150, 654, shadeOpacity: .23f);
            UI.IconButton(card, "Back", "back", new Vector2(0, 1), 48, -46, 53, EnterSettings, "orange_square_blank");
            UI.Button(card, "How to play", -135, 201, 252, 54, () => DrawControls(false), !customize);
            UI.Button(card, "Customize", 135, 201, 252, 54, () => DrawControls(true), customize);
            if (customize) Customize(card);
            else HowToPlay(card);
        }

        void BeginControlDraft()
        {
            selectedControl = "Move";
            draftPlacement = Prefs.placement.Copy();
        }

        string EquippedAbility => Save?.equipped ?? Campaign.Abilities[0];

        RawImage DrawControlStage(RectTransform area,Texture2D art)
        {
            var view=ChronicleUI.Rect(area,"Gameplay backdrop",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var image=UI.Picture(view,art);
            FitControlPicture(image,area);
            return image;
        }

        static void FitControlPicture(RawImage image, RectTransform area)
        {
            float aspect=area.rect.width/area.rect.height;
            float source=(float)image.texture.width/image.texture.height;
            float width=Mathf.Min(1,aspect/source), height=Mathf.Min(1,source/aspect);
            image.uvRect=new Rect((1-width)*.5f,(1-height)*.5f,width,height);
        }

        void HowToPlay(RectTransform card)
        {
            var lessons = new (string action, string gesture, string instruction)[]
            {
                ("Move", "Drag the stick", "Slide your thumb in the direction you want to walk. Lift it to stop."),
                ("Jump", "Tap or hold", "Tap for a short hop. Hold Jump a little longer to jump higher."),
                ("Attack", "Tap or hold and drag", "Tap to fire along your last aim or facing direction. Hold and drag to aim and keep firing. Lift to stop."),
                ("Dodge", "Face and tap", "Face the way you want to dodge, then tap to dash in that direction."),
                ("Special", "Tap when ready", "Tap to use your equipped Anting-Anting ability. It recharges after use."),
                ("Pause", "Tap to pause", "Tap Pause to stop the action. Choose Resume when you are ready to play.")
            };
            var trail = ChronicleUI.At(card, "Practice trail", Center, -204, -4, 640, 320);
            DrawControlStage(trail,Illustrations.Texture("Design/controls_trail"));
            var demo=trail.gameObject.AddComponent<ControlLessonDemo>();
            demo.Prepare(trail,EquippedAbility,Balance,BuildLessonPause(trail));

            var detail = ChronicleUI.At(card, "Lesson", Center, 336, -4, 386, 306);
            var gesture = UI.Label(ChronicleUI.At(detail, "Gesture", Center, 0, 87, 344, 38),
                "", 25, ChronicleUI.Gold, TextAnchor.MiddleLeft, strong: true);
            var heading = UI.Label(ChronicleUI.At(detail, "Action", Center, 0, 30, 344, 71),
                "", 47, ChronicleUI.Paper, TextAnchor.MiddleLeft, display: true);
            var instruction = UI.Label(ChronicleUI.At(detail, "Instruction", Center, 0, -76, 344, 138),
                "", 27, ChronicleUI.Paper, TextAnchor.UpperLeft);

            var rail = ChronicleUI.At(card, "Lesson selector", Center, 0, -235, 1050, 101);
            var pads = new RectTransform[lessons.Length];
            var choices = new Image[lessons.Length];
            var markers = new Image[lessons.Length];
            var resting = new Color32(50, 59, 86, 255);
            var selected = new Color32(111, 53, 76, 255);
            void Show(int index)
            {
                for (int i = 0; i < lessons.Length; i++)
                {
                    bool active = i == index;
                    pads[i].gameObject.SetActive(active);
                    choices[i].color = active ? selected : resting;
                    markers[i].enabled = active;
                }
                demo.Show(lessons[index].action);
                gesture.text = lessons[index].gesture;
                heading.text = ControlPlacement.Label(lessons[index].action);
                instruction.text = lessons[index].instruction;
                if(lessons[index].action=="Special")
                {
                    int equipped=Array.IndexOf(Campaign.Abilities,EquippedAbility);
                    gesture.text=Campaign.AbilityNames[equipped];
                    instruction.text="Tap when ready. "+Campaign.AbilityEffects[equipped]+".";
                }
            }
            for (int i = 0; i < lessons.Length; i++)
            {
                string action = lessons[i].action;
                string icon = ChronicleUI.PadIcon(action,EquippedAbility);
                pads[i] = UI.LessonPad(trail, action, icon, Prefs.placement);
                var tab = ChronicleUI.At(rail, "Learn " + action, Center, (i - (lessons.Length-1)*.5f) * 170, 0, 164, 101);
                choices[i] = ChronicleUI.Background(tab, resting);
                int index = i;
                UI.SelectableTile(choices[i], () => Show(index));
                ChronicleUI.Skin(ChronicleUI.At(tab, "Icon", Center, 0, 15, 48, 48), icon);
                if (action == "Move")
                    ChronicleUI.Skin(ChronicleUI.At(tab, "Thumb", Center, 0, 15, 16, 16), "joystick_thumb");
                UI.Line(tab, ControlPlacement.Label(action), 22, 0, -24, 142, 36, ChronicleUI.Paper);
                markers[i] = ChronicleUI.Background(ChronicleUI.At(tab, "Selected", Center, 0, -48, 144, 4), ChronicleUI.Gold);
            }
            Show(0);
        }

        void Customize(RectTransform card)
        {
            var presets = ChronicleUI.At(card, "Presets", Center, -170, -274, 704, 48);
            string[] names = { "Default", "Compact", "Left-handed", "Right-handed" };
            for (int i = 0; i < names.Length; i++)
            {
                string preset = names[i];
                UI.Button(presets, preset, (i - 1.5f) * 174, 0, 170, 48, () =>
                {
                    draftPlacement.UsePreset(preset);
                    DrawControls(true);
                }, preset == draftPlacement.preset, captionSize: 18);
            }
            var preview = ChronicleUI.At(card, "Live preview", Center, -170, -41, 704, 396);
            var stagePicture=DrawControlStage(preview,Resources.Load<Texture2D>("JuanTamadBackgrounds/02-Haunted-Forest/Base"));

            var vitals=ChronicleUI.At(preview,"Player status",Vector2.up,0,0,320,98);
            vitals.pivot=Vector2.up;
            var healthText=UI.PlayerHealth(vitals,out var previewFill);
            int hp=stage?.Juan.HP ?? Balance.health;
            healthText.text=$"{hp} / {Balance.health}";
            previewFill.fillAmount=(float)hp/Balance.health;

            var options = ChronicleUI.At(card, "Adjustments", Center, 367, -41, 312, 396);
            var presetLabel = UI.Line(options, draftPlacement.preset + " layout", 21, 0, 164, 280, 32, ChronicleUI.Gold);
            var selected = UI.Heading(options, "", 32, 0, 118, 280, 54);
            var sizeLabel = ControlLabel(options, "Size", 63);
            var opacityLabel = ControlLabel(options, "Opacity", -23);
            Slider size = null, opacity = null;
            Action<string> show = null;
            void UpdatePreset() => presetLabel.text = draftPlacement.preset + " layout";
            void Select(string action)
            {
                selectedControl = action;
                var value = draftPlacement.Read(action);
                selected.text = action == "Move" ? "Movement" : ControlPlacement.Label(action);
                size.SetValueWithoutNotify(value.Scale);
                opacity.SetValueWithoutNotify(value.Opacity);
                Percent(sizeLabel, value.Scale);
                Percent(opacityLabel, value.Opacity);
                show(action);
            }
            void Adjust()
            {
                draftPlacement.Adjust(selectedControl, size.value, opacity.value);
                UpdatePreset();
                Select(selectedControl);
            }
            size = UI.Slider(options, "Button size", 0, 28, 271, Preferences.MinControlSize, Preferences.MaxControlSize, 1, _ => Adjust());
            opacity = UI.Slider(options, "Button opacity", 0, -58, 271, Preferences.MinControlOpacity, Preferences.MaxControlOpacity,
                Preferences.DefaultControlOpacity, _ => Adjust());
            var help=UI.Line(options, "", 20, 0, -110, 282, 58, ChronicleUI.Paper);
            UI.Button(card, "Cancel", 280, -274, 140, 52, EnterSettings);
            var apply = UI.Button(card, "Apply", 443, -274, 162, 52, () =>
            {
                Prefs.placement = draftPlacement.Copy();
                Changed(EnterSettings);
            }, true);
            show = UI.ControlPreview(preview, draftPlacement, Select, UpdatePreset, overlaps =>
            {
                help.text=overlaps?"Controls overlap. Drag them apart.":"Tap a control to edit it. Drag to move it.";
                apply.interactable=!overlaps;
            },EquippedAbility);
            Select(selectedControl);
            UI.FitControlPreview(preview,()=>
            {
                FitControlPicture(stagePicture,preview);
                vitals.localScale=Vector3.one*(preview.rect.height/720f);
                show(selectedControl);
            });

            UI.Button(options, "Reset defaults", 0, -164, 253, 49, () =>
            {
                draftPlacement.Reset();
                DrawControls(true);
            });
        }

        Text ControlLabel(RectTransform parent, string label, float y)
        {
            UI.Label(ChronicleUI.At(parent, label + " label", Center, -66, y, 125, 32), label, 20,
                ChronicleUI.Paper, TextAnchor.MiddleLeft);
            return UI.Label(ChronicleUI.At(parent, label + " value", Center, 89, y, 82, 32), "", 20,
                ChronicleUI.Gold, TextAnchor.MiddleRight, true);
        }

        static void Percent(Text label, float value) => label.text = $"{Mathf.RoundToInt(value * 100)}%";

        void Changed(Action redraw)
        {
            ApplySettings();
            PersistPreferences();
            Persist(redraw);
        }

        void PersistPreferences()
        {
            if (!useGlobalPreferences) return;
            PlayerPrefs.SetString("chronicles.settings", JsonUtility.ToJson(Prefs));
            PlayerPrefs.Save();
        }

        void CloseSettings()
        {
            PersistPreferences();
            Persist(() =>
            {
                if (settingsReturn == "pause") DrawPause();
                else MainMenu();
            });
        }
    }
}
