using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AntingAnting
{
    [Serializable] public sealed class Preferences
    {
        public const float MinControlSize = .5f, MaxControlSize = 1.5f, DefaultControlSize = 1f;
        public const float MinControlOpacity = .2f, MaxControlOpacity = 1f, DefaultControlOpacity = .8f;
        public float music = .8f, sfx = .8f, controlSize = DefaultControlSize, controlOpacity = DefaultControlOpacity;
        public bool reducedMotion, lowFrameRate, vibration = true;
        public bool disableCameraShake;
        public ControlPlacement placement = new ControlPlacement();
    }

    [Serializable] public sealed class KeySite { public string stage, site; }

    [Serializable] public sealed class Campaign
    {
        public int version = 2, seed, mapState, storyPanel;
        public long revision;
        public bool started, medallion;
        public bool hasMapPosition;
        public float mapX, mapY;
        public List<string> clears = new List<string>(), keys = new List<string>(), stories = new List<string>(),
            endings = new List<string>(), unlockedStages = new List<string>(), specials = new List<string>{"shield"};
        public List<KeySite> sites = new List<KeySite>();
        public List<string> heard = new List<string>();
        public string attempt = "", checkpoint = "start", equipped = "shield", returnNode = "bayan", pendingStory = "", pendingEnding = "";
        public Preferences settings = new Preferences();

        public static readonly string[] Stages = {"bayan","forest","river","mountain"};
        public static readonly string[] Abilities = {"shield","big_blast","piercing","burning"};
        public static readonly string[] Names = {"Burning Bayan","Haunted Forest","Long River","Mountain of Darkness"};
        public static readonly string[] BossNames = {"Tikbalang","Kapre","Bakunawa","Mangkukulam"};
        public static readonly string[] AbilityNames = {"Anting-Anting Shield","Big Blast","Piercing","Burning"};
        public static readonly string[] AbilityEffects = {"Blocks one hit","Long-range explosive shot","8 seconds of piercing fire","8 seconds of burning shots"};
        public static int Index(string id) => Array.IndexOf(Stages,id);
        public static void Add(List<string> list,string id) { if (!list.Contains(id)) list.Add(id); }
        public static Campaign New(int seed, Preferences preferences)
        {
            var c = new Campaign {seed=seed, started=true, pendingStory="prologue", settings=preferences ?? new Preferences()};
            var rng = new System.Random(seed);
            foreach (var stage in Stages) c.sites.Add(new KeySite{stage=stage,site=stage+"-"+(1+rng.Next(3))});
            return c;
        }
        public string Site(string stage) => sites.Find(s=>s!=null && s.stage==stage)?.site;
        public bool Collect(string stage)
        {
            if (attempt!="" || pendingStory!="" || !unlockedStages.Contains(stage) || keys.Contains(stage)) return false;
            keys.Add(stage);
            return true;
        }
        public void FinishStory(string story)
        {
            if(story!=pendingStory)return;
            Add(stories,story);
            pendingStory="";
            storyPanel=0;
            if (story=="medallion")
            {
                medallion=true;
                mapState=Math.Max(1,mapState);
                Add(unlockedStages,"bayan");
            }
            if (story=="pedro" && !stories.Contains("family")) pendingStory="family";
            if (story=="good" || story=="bad") { Add(endings,story); pendingEnding=""; }
        }
        public void Begin(string stage,string special)
        {
            if (!unlockedStages.Contains(stage) || !specials.Contains(special)) throw new InvalidOperationException("Locked stage or ability");
            attempt=returnNode=stage; equipped=special; checkpoint="start"; hasMapPosition=false;
        }
        public void Win(string stage)
        {
            if (attempt!=stage || Index(stage)<0) return;
            int i=Index(stage);
            bool first=!clears.Contains(stage);
            Add(clears,stage);
            mapState=Math.Max(mapState,i+2);
            if (i<3) { Add(unlockedStages,Stages[i+1]); Add(specials,Abilities[i+1]); }
            returnNode=stage; attempt=""; checkpoint="start";
            storyPanel=0;
            if (i==3) pendingStory=pendingEnding=Array.TrueForAll(Stages,keys.Contains)?"good":"bad";
            else if (first) pendingStory=new[]{"home","captives","pedro"}[i];
        }
        public bool Valid()
        {
            if (version!=2 || !started || revision<0 || revision==long.MaxValue || mapState<0 || mapState>5 || settings==null || sites==null || sites.Count!=4 ||
                clears==null || keys==null || stories==null || endings==null || specials==null || unlockedStages==null) return false;
            foreach (var s in Stages)
            {
                string site=Site(s);
                if (site!=s+"-1" && site!=s+"-2" && site!=s+"-3") return false;
            }
            if(Index(returnNode)<0 || Array.IndexOf(Abilities,equipped)<0 || !specials.Contains(equipped) ||
               (checkpoint!="start" && checkpoint!="route" && checkpoint!="boss") || attempt==null ||
               (attempt!="" && !unlockedStages.Contains(attempt)))return false;
            if(hasMapPosition && (attempt!="" || !InRange(mapX,-12,12) || !InRange(mapY,-6,6)))return false;
            if(heard==null || !Distinct(heard) || !heard.TrueForAll(KnownExchange))return false;
            if(!Distinct(keys) || !Distinct(clears) || !Distinct(unlockedStages) || !Distinct(specials) ||
               !Distinct(stories) || !Distinct(endings) || !keys.TrueForAll(k=>Index(k)>=0))return false;
            if((!medallion && clears.Count!=0) || !keys.TrueForAll(unlockedStages.Contains))return false;
            if(clears.Count>4 || mapState!=(medallion?1+clears.Count:0) ||
               unlockedStages.Count!=(medallion?Math.Min(4,1+clears.Count):0) || specials.Count!=Math.Min(4,1+clears.Count))return false;
            for(int i=0;i<Stages.Length;i++)
                if(clears.Contains(Stages[i])!=(i<clears.Count) || unlockedStages.Contains(Stages[i])!=(i<unlockedStages.Count) ||
                   specials.Contains(Abilities[i])!=(i<specials.Count))return false;
            if(storyPanel<0 || storyPanel>=24 || pendingStory=="" && storyPanel!=0 ||
               !KnownStory(pendingStory) || !stories.TrueForAll(s=>s!="" && KnownStory(s)) ||
               !endings.TrueForAll(e=>e=="good" || e=="bad"))return false;
            if(pendingEnding!="" && (pendingEnding!=pendingStory || (pendingEnding!="good" && pendingEnding!="bad")))return false;
            if((pendingStory=="good" || pendingStory=="bad") && pendingEnding!=pendingStory)return false;
            if((pendingEnding!="" || endings.Count!=0) && clears.Count!=4)return false;
            if(pendingEnding!="" && pendingEnding!=(keys.Count==4?"good":"bad"))return false;
            return InRange(settings.music,0,1) && InRange(settings.sfx,0,1) &&
                   InRange(settings.controlSize, Preferences.MinControlSize, Preferences.MaxControlSize) &&
                   InRange(settings.controlOpacity, Preferences.MinControlOpacity, 1.01f);
        }
        static bool InRange(float value,float min,float max)=>value>=min && value<=max;
        static bool Distinct(List<string> values)=>new HashSet<string>(values).Count==values.Count;
        static bool KnownExchange(string id)
        {
            return id=="bayan-road" || id=="bayan-shot" || id=="bayan-shield" || id=="bayan-intro" ||
                id=="bayan-challenge" || id=="forest-road" || id=="forest-intro" || id=="forest-challenge" ||
                id=="river-road" || id=="river-intro" || id=="river-challenge" || id=="mountain-challenge";
        }
        static bool KnownStory(string s)=>s=="" || s=="prologue" || s=="medallion" || s=="home" || s=="captives" ||
            s=="pedro" || s=="family" || s=="reveal" || s=="good" || s=="bad";
    }

    public sealed class CampaignStore
    {
        readonly string path; public string Notice {get; private set;}
        public CampaignStore(string directory) {path=Path.Combine(directory,"campaign.json");}
        public bool HasSaveFiles=>File.Exists(path) || File.Exists(path+".tmp") || File.Exists(path+".bak");
        Campaign Read(string filename)
        {
            if (!File.Exists(filename)) return null;
            try
            {
                var doc=JObject.Parse(File.ReadAllText(filename));
                if(doc["version"]?.Type!=JTokenType.Integer)return null;
                var serializer=JsonSerializer.Create(new JsonSerializerSettings{ObjectCreationHandling=ObjectCreationHandling.Replace});
                var c=doc.ToObject<Campaign>(serializer);
                if (c!=null && c.version==1 && c.sites!=null && c.sites.Count==4)
                {
                    c.version=2; c.settings=c.settings??new Preferences();
                    c.pendingEnding=c.pendingEnding??""; c.endings=c.endings??new List<string>();
                }
                return c!=null && c.Valid()?c:null;
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is ArgumentException || ex is OverflowException || ex is UnauthorizedAccessException) { return null; }
        }
        public Campaign Load()
        {
            Notice="";
            Campaign best=null;string chosen="";
            foreach (string suffix in new[]{"",".tmp",".bak"})
            {
                var c=Read(path+suffix);
                if(c!=null && (best==null || c.revision>best.revision)){best=c;chosen=suffix;}
            }
            if(best!=null){if(chosen!="")Notice="Progress recovered from the saved copy.";return best;}
            if(HasSaveFiles) Notice="Saved progress could not be read. The original files are retained.";
            return null;
        }
        public bool Save(Campaign c)
        {
            if (c==null || !c.Valid()) {Notice="Progress could not be saved because its campaign data is inconsistent.";return false;}
            try
            {
                string temp=path+".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var primary=Read(path);var backup=Read(path+".bak");var staged=Read(temp);
                c.revision=1+Math.Max(Math.Max(c.revision,primary?.revision??0),Math.Max(backup?.revision??0,staged?.revision??0));
                // A newer staged revision can contain a pickup absent from both older files.
                if(staged!=null && staged.revision>(primary?.revision??-1) && staged.revision>(backup?.revision??-1))
                {
                    File.Copy(temp,path+".bak",true);
                    backup=Read(path+".bak");
                    if(backup?.revision!=staged.revision) throw new IOException("Could not preserve recovered progress");
                }
                byte[] bytes=Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(c));
                using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) {stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
                if(Read(temp)==null) throw new IOException("Save validation failed");
                if(File.Exists(path))
                {
                    // Only a verified primary can replace the last usable backup.
                    if(primary!=null && (backup==null || primary.revision>=backup.revision)) File.Copy(path,path+".bak",true);
                    try {File.Replace(temp,path,null);}
                    catch(Exception e) when(e is PlatformNotSupportedException || e is IOException)
                    { File.Copy(temp,path,true); if(Read(path)==null) throw; File.Delete(temp); }
                }
                else File.Move(temp,path);
                Notice=""; return true;
            }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
            { Notice="Progress could not be saved: "+ex.Message; return false; }
        }
    }
}
