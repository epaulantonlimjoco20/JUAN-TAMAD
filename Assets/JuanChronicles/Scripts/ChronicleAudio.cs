using System.Collections.Generic;
using UnityEngine;

namespace AntingAnting
{
    public sealed class ChronicleAudio
    {
        readonly AudioSource[] voices = new AudioSource[5];
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Preferences settings;
        AudioSource ambience;
        readonly AudioSource outcome;
        float lastHit=-1, lastSplash=-1;
        int voice;

        public ChronicleAudio(GameObject host, Preferences preferences)
        {
            settings = preferences;
            for (int i = 0; i < voices.Length; i++)
                voices[i] = Source(host);
            foreach (string name in new[] { "jump", "shot", "shield", "blast", "hurt", "key", "splash" })
                clips.Add(name, Resources.Load<AudioClip>("Chronicles/Feedback/" + name));
            environment=Source(host);environment.loop=true;
            creature=Source(host);
            entrance=Source(host);entrance.ignoreListenerPause=true;
            LoadCombat();
            ambience=Source(host);
            fading=Source(host);
            ambience.loop=fading.loop=true;
            tap=Source(host);reaction=Source(host);turn=Source(host);call=Source(host);
            tap.ignoreListenerPause=reaction.ignoreListenerPause=call.ignoreListenerPause=true;
            outcome=Source(host);
            outcome.ignoreListenerPause=true;
        }

        static AudioSource Source(GameObject host)
        {
            var source=host.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=0;
            return source;
        }

        const string ScorePath="Chronicles/Score/";
        readonly AudioSource tap, reaction, turn, call;
        AudioSource fading;
        float fade=1;
        string currentSong, beforeDialogue;
        public bool Reactions => PlayerPrefs.GetInt("JT.Audio.Reactions",0)!=0;
        public void ToggleReactions()
        {
            PlayerPrefs.SetInt("JT.Audio.Reactions",Reactions?0:1);
            PlayerPrefs.Save();
        }

        static AudioClip Cue(string name)=>Resources.Load<AudioClip>(ScorePath+name);
        public void Tap()
        {
            if(settings.sfx>0)tap.PlayOneShot(Cue("tap"),settings.sfx*.38f);
        }

        string[] pending;
        int cursor;
        float delay;
        void ClearReactions()
        {
            pending=null;reaction.Stop();
        }
        void NextReaction()
        {
            reaction.clip=Cue(pending[cursor++]);
            reaction.volume=settings.sfx*.47f;
            reaction.Play();
            delay=reaction.clip.length+.145f;
            if(cursor>=pending.Length)pending=null;
        }
        public void PauseDialogue()
        {
            ambience.ignoreListenerPause=fading.ignoreListenerPause=false;
            ClearReactions();
            call.Stop();entrance.Stop();
        }
        public void Tick()
        {
            if(pending!=null && (delay-=Time.unscaledDeltaTime)<=0)NextReaction();
            if(fade>=1 || (AudioListener.pause && !ambience.ignoreListenerPause))return;
            fade=Mathf.Min(1,fade+Time.unscaledDeltaTime/.6f);
            SetVolume();
            if(fade>=1){fading.Stop();fading.clip=null;}
        }
        public void SetVolume()
        {
            ambience.volume=settings.music*.69f*fade;
            fading.volume=settings.music*.69f*(1-fade);
        }
        public void Music(string song,bool overPause=false)
        {
            if(currentSong!=song)
            {
                var clip=Cue(song);
                if(!clip){Debug.LogWarning("Missing soundtrack cue "+song);return;}
                fading.Stop();
                var old=ambience;ambience=fading;fading=old;
                ambience.clip=clip;
                currentSong=song;
                fade=0;
                SetVolume();
                ambience.Play();
            }
            fading.ignoreListenerPause=ambience.ignoreListenerPause=overPause;
        }
        // All combat files come from the approved mix. Shot timing stays with Juan's animation.
        const string CombatRoot="Chronicles/Combat/";
        static readonly string[] actors={
            "v_tiktik","v_tiyanak","v_manananggal","f_duwende","f_aswang",
            "f_flying_aswang","f_forest_tiktik","r_shokoy","r_sirena","r_flying_aswang",
            "v_tikbalang","f_kapre","r_bakunawa","mangkukulam","eclipse"
        };
        readonly AudioSource environment,creature,entrance;
        readonly AudioClip[] snap=new AudioClip[3],cries=new AudioClip[15],rushes=new AudioClip[15];
        int nextShot;
        float nextCry,nextRush,nextSwipe;
        bool inCombat;
        public float EnvironmentLevel {get;private set;}=Mathf.Clamp01(PlayerPrefs.GetFloat("JT.Mix.Ambience",.67f));
        public float CreatureLevel {get;private set;}=Mathf.Clamp01(PlayerPrefs.GetFloat("JT.Mix.Creatures",.80f));
        public void SetEnvironment(float level)
        {
            EnvironmentLevel=Mathf.Clamp01(level);
            PlayerPrefs.SetFloat("JT.Mix.Ambience",EnvironmentLevel);
            environment.volume=EnvironmentLevel*.68f;
        }
        public void SetCreatures(float level)
        {
            CreatureLevel=Mathf.Clamp01(level);
            PlayerPrefs.SetFloat("JT.Mix.Creatures",CreatureLevel);
            creature.volume=CreatureLevel*.72f;
            call.volume=CreatureLevel*.93f;
        }
        static AudioClip CombatClip(string key)=>Resources.Load<AudioClip>(CombatRoot+key);
        void LoadCombat()
        {
            for(int i=0;i<snap.Length;i++)snap[i]=CombatClip("snap"+i);
            for(int i=0;i<actors.Length;i++){
                cries[i]=CombatClip("cry"+i);
                rushes[i]=CombatClip("rush"+i);
            }
            foreach(string key in new[]{"evade","flame","guard","impact","piercing","slam","swipe","thud"})
                clips[key]=CombatClip(key);
            clips["shield"]=clips["guard"];
            clips["blast"]=clips["slam"];
            clips["enemy hit"]=clips["impact"];
        }
        public void Creature(string kind,bool attacking,bool defeated=false)
        {
            if(!inCombat)return;
            int i=System.Array.IndexOf(actors,kind);
            if(i<0)return;
            float now=Time.time;
            if(attacking)
            {
                if(now<nextRush)return;
                nextRush=now+.48f;
                if(now>=nextSwipe){Play("swipe");nextSwipe=now+.42f;}
            }
            else
            {
                if(now<nextCry || (creature.isPlaying && !defeated))return;
                nextCry=now+(defeated?.62f:1.28f);
            }
            if(CreatureLevel<=0 || call.isPlaying)return;
            creature.Stop();
            creature.clip=attacking?rushes[i]:cries[i];
            creature.pitch=defeated?.72f:1f;
            creature.volume=CreatureLevel*(defeated?.48f:attacking?.68f:.80f);
            if(creature.clip)creature.Play();
        }
        void StartEnvironment(string stage)
        {
            environment.Stop();
            inCombat=Campaign.Index(stage)>=0;
            if(!inCombat)return;
            nextShot=0;
            nextCry=nextRush=nextSwipe=0;
            lastHit=lastSplash=-1;
            environment.clip=CombatClip(stage);
            environment.volume=EnvironmentLevel*.68f;
            if(environment.clip)environment.Play();
        }
        void StopEnvironment()
        {
            inCombat=false;
            environment.Stop();environment.clip=null;
            creature.Stop();entrance.Stop();call.Stop();
        }

        public void StartAmbience(string stage)
        {
            StartEnvironment(stage);
            switch(stage)
            {
                case "menu": Music("call");break;
                case "bayan": Music("pathfinder");break;
                case "forest": Music("hour-of-the-witch");break;
                case "river": Music("wind");break;
                case "mountain": Music("path-through-the-mountains");break;
            }
        }
        public void Map(int state)=>Music(new[]{"magic","ops","uprising","magic","sentinel","born-of-the-sky"}[state]);
        public void Boss(int index)
        {
            Music(new[]{"wild","goliath","the-great-sea","incantation","monomyth-the-fury"}[index]);
            call.Stop();
            creature.Stop();
            entrance.Stop();
            entrance.clip=clips["slam"];
            entrance.volume=settings.sfx*.42f;
            entrance.pitch=.79f;
            Play("swipe");
            if(entrance.clip)entrance.PlayDelayed(.46f);
            call.clip=cries[10+index];
            call.volume=CreatureLevel*.93f;
            if(call.clip)call.PlayDelayed(.67f);
            nextRush=nextCry=Time.time+2.4f;
        }
        public void Comic(string story,int panel)
        {
            switch(story)
            {
                case "prologue": Music("juan");break;
                case "medallion": case "reveal": Music("magic");break;
                case "captives": case "good": Music("wind");break;
                default: Music("quiet");break;
            }
            if(panel%6==0)turn.PlayOneShot(Cue("bookFlip"+(1+panel/6%3)),settings.sfx*.13f);
            React(story,panel);
        }
        public void Dialogue(string id,int line)
        {
            if(beforeDialogue==null)beforeDialogue=currentSong;
            string song=beforeDialogue;
            switch(id)
            {
                case "bayan-road":case "bayan-shot":case "bayan-shield":case "forest-road":song="ops";break;
                case "river-road":song="magic";break;
                case "mountain-challenge":song="incantation";break;
            }
            if(song!=null)Music(song,true);
            React(id,line);
        }
        public void EndDialogue()
        {
            ClearReactions();
            if(beforeDialogue!=null)Music(beforeDialogue);
            beforeDialogue=null;
        }
        static readonly Dictionary<string,string[]> cues=new Dictionary<string,string[]>
        {
            { "prologue", new[]{"","hey","sigh","huff","oh heh","","kid1","kid2","kid3 heh","mom","","","ask","huh yes","doubt","sigh","kid4",""} },
            { "medallion", new[]{"","","","grin","oh","","sigh","huh","","","gasp","huff"} },
            { "home", new[]{"gasp","","breath","","","soft"} },
            { "captives", new[]{"","","","heavy","sigh",""} },
            { "pedro", new[]{"","","","kid5","","kid6","kid7 huff","","kid8","","",""} },
            { "family", new[]{"","","kid4","kid9 sigh","soft",""} },
            { "reveal", new[]{"","smile","","grin","","huff","","smile","","grin","","evil"} },
            { "good", new[]{"","heavy","huh","","","","","hey","laugh","","oh","heh","kid1","","soft","mom","kid7","kid6 heh hey huh","","","","","","sigh"} },
            { "bad", new[]{"","","heavy huh","grunt","","","","","","","oh","","","","","breath","","","","gasp","","","grin",""} },
            { "bayan-road", new[]{"sigh"} },
            { "bayan-shot", new[]{"huh","heh"} },
            { "bayan-shield", new[]{"oh","","heh"} },
            { "forest-road", new[]{"huff","inhale","heh"} },
            { "river-road", new[]{"sigh"} },
            { "bayan-intro", new[]{"neigh","huh"} },
            { "bayan-challenge", new[]{"snort","heh","whinny","huff"} },
            { "forest-intro", new[]{"inhale","oh","chest","sigh"} },
            { "forest-challenge", new[]{"growl","huh","rumble","gasp","exhale"} },
            { "river-intro", new[]{"bellow","huh"} },
            { "river-challenge", new[]{"hiss","sigh","snarl","huff","roar"} },
            { "mountain-challenge", new[]{"grin","breath","evil","huff","heavy","heh"} },
        };
        void React(string id,int line)
        {
            ClearReactions();
            if(!Reactions || settings.sfx<=0 || !cues.TryGetValue(id,out var rows) || line>=rows.Length || rows[line]=="")return;
            pending=rows[line].Split(new[]{' '},System.StringSplitOptions.RemoveEmptyEntries);
            cursor=0;
            NextReaction();
        }

        // Stage completion and defeat keep their original cues when the result screen pauses the listener.
        public void PlayOutcome(bool won)
        {
            Music(won?"born-of-the-sky":"uprising",true);
            StopEnvironment();
            if(settings.sfx<=0)return;
            outcome.clip=clips[won?"key":"hurt"];
            outcome.volume=settings.sfx*(won?.48f:.31f);
            outcome.pitch=won?1:.89f;
            outcome.Play();
        }

        public void Play(string name)
        {
#if UNITY_ANDROID || UNITY_IOS
            if (settings.vibration && Application.isMobilePlatform && (name == "hurt" || name == "key"))
                Handheld.Vibrate();
#endif
            if (settings.sfx <= 0 || !clips.TryGetValue(name, out var clip) || !clip) return;
            if(name=="enemy hit")
            {
                if(Time.unscaledTime-lastHit<.11f)return;
                lastHit=Time.unscaledTime;
            }
            if (name == "splash")
            {
                if (Time.unscaledTime - lastSplash < .19f) return;
                lastSplash = Time.unscaledTime;
            }
            if(name=="shot")
            {
                clip=snap[nextShot] ? snap[nextShot] : clip;
                nextShot=(nextShot+1)%snap.Length;
            }
            var source = voices[voice];
            voice = (voice + 1) % voices.Length;
            source.clip = clip;
            float gain=name=="shot"?.80f:name=="enemy hit"?.28f:name=="splash"?.34f:
                name=="swipe"?.42f:name=="thud"?.66f:name=="key"?1f:.71f;
            source.volume = settings.sfx * gain;
            source.pitch = 1f;
            source.Play();
        }

        public void Stop()
        {
            StopEnvironment();
            foreach(var source in voices)source.Stop();
            ambience.Stop();ambience.clip=null;
            outcome.Stop();call.Stop();turn.Stop();ClearReactions();
            fading.Stop();fading.clip=null;fade=1;
            currentSong=beforeDialogue=null;
        }
    }
}
