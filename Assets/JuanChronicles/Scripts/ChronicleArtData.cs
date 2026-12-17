using System;

namespace AntingAnting
{
    [Serializable] public class Cel
    {
        public string tex; public int x,y,w,h;
        public float px,py,dx,dy,worldW,worldH,sx,sy,duration,fall;
        public string[] events;
    }

    [Serializable] public class Reel
    {
        public string id; public bool loop; public Cel[] frames; public float settledPivotHeight;
        [NonSerialized] public float length;
    }
    [Serializable] public class StoryInfo { public string id; public int pages,panels; }
    [Serializable] public sealed class SpokenLine { public string speaker,text; }
    [Serializable] public sealed class Exchange { public string id; public SpokenLine[] lines; }
    [Serializable] public sealed class DialogueBook { public Exchange[] exchanges; }
    [Serializable] public class Pattern
    {
        public string id,sprite,impact_sprite,child_sprite;
        public float[] releases_s,spread_deg;
        public float recovery_s,pose_recover_after_release_s,speed,ttl,radius,gravity,min_travel_s,max_travel_s,drift_s,drift_speed,lock_s,split_s,child_speed,child_radius,child_ttl;
    }
    [Serializable] public class AimSource {public string id;public float x,y,speed,gravity;}
    [Serializable] public class RiverShot {public string id;public int count;}
    [Serializable] public class Book {public Reel[] clips; public StoryInfo[] stories; public Pattern[] patterns;public AimSource[] aims;public RiverShot[] riverShots; public int firstHP,eclipseHP;}

    public sealed class ReelClock
    {
        readonly AttackTimeline track=new AttackTimeline();
        Reel timing;
        float left;
        bool entered;
        int occurrence;
        public long Instance=>track.Instance;
        public int Frame {get;private set;}
        public bool Done {get;private set;}
        public event Action<int> Draw;
        public event Action<string> Marker;

        public void Play(Reel clip)
        {
            timing=clip;Frame=0;Done=false;entered=false;occurrence=0;track.Begin();
            left=clip.frames[0].duration;Draw?.Invoke(Frame);
        }
        public void Tick(float dt)
        {
            if(timing==null || Done || dt<=0)return;
            long id=Instance;
            while(!Done)
            {
                if(!entered)
                {
                    entered=true;
                    var markers=timing.frames[Frame].events;
                    for(int i=0;i<markers.Length;i++)
                    {
                        if(track.Cross(id,occurrence++))Marker?.Invoke(markers[i]);
                        if(Instance!=id)return;
                    }
                }
                if(dt+.000001f<left){left-=dt;return;}
                dt=Math.Max(0,dt-left);
                if(++Frame==timing.frames.Length)
                {
                    if(!timing.loop){Frame--;Done=true;return;}
                    Frame=0;occurrence=0;track.Begin();id=Instance;
                }
                entered=false;left=timing.frames[Frame].duration;Draw?.Invoke(Frame);
            }
        }
    }
}
