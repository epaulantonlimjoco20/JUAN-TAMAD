using System;
using System.Collections.Generic;
using UnityEngine;

namespace AntingAnting
{
    public sealed class Projectiles
    {
        public sealed class Bolt
        {
            public GameObject root; public ReelPlayer art; public Vector2 p,v; public bool live,player,locked;
            public string buff,kind,impact; public int damage,owner; public long id;
            public float radius,age,life,gravity,heading,speed,push;
            public Pattern pattern; public readonly HashSet<int> hits=new HashSet<int>();
        }
        readonly StageRun run; readonly List<Bolt> all=new List<Bolt>(48);
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        public IReadOnlyList<Bolt> BoltsUnderTest => all;
#endif
        readonly RaycastHit2D[] hits=new RaycastHit2D[64];
        readonly HashSet<int> retiringOwners=new HashSet<int>();
        bool stepping;
        readonly ContactFilter2D hostile,friendly;
        long serial;
        public Projectiles(StageRun stage)
        {
            run=stage;hostile=Filter(StageRun.PlayerLayer);friendly=Filter(StageRun.EnemyLayer);
        }
        static ContactFilter2D Filter(int team)
        {var f=new ContactFilter2D();f.SetLayerMask((1<<StageRun.WorldLayer)|(1<<team));f.useTriggers=true;return f;}
        Bolt Spawn(Vector2 p,Vector2 v,string clip)
        {
            Bolt s=null;
            foreach(var it in all)if(!it.live){s=it;break;}
            if(s==null)
            {
                var go=new GameObject("Projectile");go.transform.SetParent(run.Root,false);
                s=new Bolt{root=go,art=new ReelPlayer(go.transform,18)};all.Add(s);
            }
            s.live=true;s.p=p;s.v=v;s.age=s.gravity=s.heading=s.push=0;s.life=3.0f;s.radius=.13f;
            s.owner=0;s.id=++serial;s.damage=1;s.buff=s.kind=s.impact="";s.player=s.locked=false;s.pattern=null;s.hits.Clear();s.speed=v.magnitude;
            s.root.SetActive(true);s.root.transform.position=p;s.root.transform.rotation=Quaternion.identity;s.root.transform.localScale=Vector3.one;s.art.Size=1;s.art.RegistrationY=0;s.art.Mirror=false;s.art.renderer.color=Color.white;
            s.art.Play(clip);Orient(s); return s;
        }
        static void Orient(Bolt b)
        {
            if(b.v.sqrMagnitude>.00001f)
                b.root.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(b.v.y,b.v.x)*Mathf.Rad2Deg+b.heading);
        }
        public void FirePlayer(Vector2 p,Vector2 v,string clip,string buff,int damage)
        {var s=Spawn(p,v,clip);s.player=true;s.buff=buff;s.damage=damage;s.life=1.25f;}
        public void BigBlast(Vector2 origin,Vector2 direction)
        {
            var bolt=Spawn(origin,direction.normalized*20f,"juan/lazy_blast_E");
            bolt.player=true;bolt.kind="big_blast";bolt.life=1.2f;bolt.radius=.27f;
            bolt.root.transform.localScale=Vector3.one*2.15f;
        }
        public Bolt Enemy(int owner,Vector2 p,Vector2 v,string clip,float radius=.14f,float gravity=0,float heading=0)
        {var s=Spawn(p,v,clip);s.owner=owner;s.radius=radius;s.gravity=gravity;s.heading=heading;Orient(s);return s;}
        static Vector2 Rotate(Vector2 n,float deg)=>Quaternion.Euler(0,0,deg)*n;
        public const float MapUnit=1.75f/(516*.112f);
        public void Cast(int owner,Pattern pattern,Vector2 p,Vector2 target)
        {
            Vector2 delta=target-p;Vector2 n=delta.sqrMagnitude>.0001f?delta.normalized:Vector2.left;
            float speed=pattern.speed*MapUnit;
            if(pattern.id=="crescent_volley"){foreach(float a in pattern.spread_deg)PatternBolt(owner,pattern,p,Rotate(n,a)*speed);return;}
            Vector2 v=n*speed;
            if(pattern.gravity>0)
            {
                float t=Mathf.Clamp(delta.magnitude/speed,pattern.min_travel_s,pattern.max_travel_s);
                v=delta/t+Vector2.up*(.5f*pattern.gravity*MapUnit*t);
            }
            if(pattern.id=="warding_eye")v=(n*pattern.drift_speed+Vector2.up*16)*MapUnit;
            PatternBolt(owner,pattern,p,v);
        }
        void PatternBolt(int owner,Pattern pat,Vector2 p,Vector2 v)
        {
            var s=Enemy(owner,p,v,"m_fx/"+pat.sprite,pat.radius*MapUnit,-pat.gravity*MapUnit);
            s.kind=pat.id;s.pattern=pat;s.life=pat.ttl;s.speed=pat.speed*MapUnit;s.impact="m_fx/"+pat.impact_sprite;
        }
        public void Clear(int owner=0)
        {
            if(stepping && owner!=0){retiringOwners.Add(owner);return;}
            foreach(var s in all)if(s.live && (owner==0 || s.owner==owner))Retire(s);
        }
        public void ClearHostile()
        {
            foreach(var bolt in all)if(bolt.live && !bolt.player)Retire(bolt);
        }
        static void Retire(Bolt b){b.live=false;b.root.SetActive(false);}
        public void Tick(float dt)
        {
            int count=all.Count;long frontier=serial;stepping=true;
            for(int i=0;i<count;i++)
            {
                var s=all[i];if(!s.live || s.id>frontier || s.player && run.Juan.Dead)continue;
                Advance(s,dt);
            }
            stepping=false;
            foreach(int owner in retiringOwners)Clear(owner);
            retiringOwners.Clear();
        }

        void Advance(Bolt s,float remaining)
        {
            while(s.live && remaining>.000001f)
            {
                float interval=s.gravity==0?remaining:Mathf.Min(remaining,1f/60);
                float end=Mathf.Min(s.life,s.age+interval);
                if(s.kind=="warding_eye" && !s.locked)
                {
                    if(s.age<s.pattern.drift_s-.000001f)end=Mathf.Min(end,s.pattern.drift_s);
                    else end=Mathf.Min(end,s.pattern.lock_s);
                }
                if(s.kind=="sealburst")end=Mathf.Min(end,s.pattern.split_s);
                float step=Mathf.Max(0,end-s.age);
                Vector2 next=s.p+s.v*step+Vector2.up*(.5f*s.gravity*step*step);
                if(Collide(s,next))break;
                s.p=next;s.v.y+=s.gravity*step;s.age=end;remaining-=step;s.root.transform.position=next;Orient(s);
                if(s.kind=="warding_eye")
                {
                    if(!s.locked && end>=s.pattern.lock_s-.000001f)
                    {
                        s.locked=true;
                        var target=run.Juan.Center-s.p;
                        s.v=(target.sqrMagnitude>.000001f?target.normalized:(Vector2)s.root.transform.right)*s.speed;
                    }
                    else if(!s.locked && end>=s.pattern.drift_s-.000001f)s.v=Vector2.zero;
                    s.art.ShowFrame(s.locked?2:s.v==Vector2.zero?1:0);
                }
                else if(s.kind=="sealburst")
                {
                    s.art.ShowFrame(Mathf.Min(2,(int)(end*3/s.pattern.split_s)));
                    if(end>=s.pattern.split_s-.000001f)
                    {
                        Pattern pat=s.pattern;var target=run.Juan.Center-next;
                        var n=target.sqrMagnitude>.000001f?target.normalized:s.v.normalized;
                        foreach(float angle in pat.spread_deg)
                        {
                            var child=Enemy(s.owner,next,Rotate(n,angle)*pat.child_speed*MapUnit,"m_fx/"+pat.child_sprite,pat.child_radius*MapUnit);
                            child.life=pat.child_ttl;child.impact=s.impact;
                            // An impact before the split retires the parent in Collide. After a split,
                            // every shard receives the part of this tick that follows its own birth.
                            Advance(child,remaining);
                        }
                        Retire(s);
                    }
                }
                else s.art.Tick(step);
                if(s.live && s.age>=s.life-.000001f)
                {
                    if(s.kind=="big_blast")run.Explosion(s.p);
                    Retire(s);
                }
            }
        }
        bool Collide(Bolt b,Vector2 next)
        {
            Vector2 delta=next-b.p;float distance=delta.magnitude;
            int count=Physics2D.CircleCast(b.p,b.radius,distance>0?delta/distance:Vector2.right,b.player?friendly:hostile,hits,distance);
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];int layer=hit.collider.gameObject.layer;
                if(layer==StageRun.EnemyLayer)
                {
                    var enemy=hit.collider.GetComponentInParent<EnemyActor>();
                    if(!enemy || !enemy.Hittable || !b.hits.Add(enemy.SpawnId))continue;
                    if(b.kind!="big_blast")enemy.Damage(b.damage,b.buff=="burning");
                    if(b.buff=="piercing")continue;
                }
                else if(layer==StageRun.PlayerLayer)run.Juan.Hit(b.id,b.damage,false,b.push);
                if(b.kind=="big_blast")run.Explosion(hit.centroid);
                else if(b.impact!="")run.Effect(b.impact,hit.centroid);
                else if(b.player)run.Effect("juan/blast_hit",hit.centroid);
                Retire(b);return true;
            }
            if(run.Index==2 && b.p.y>run.RiverSurface && next.y<=run.RiverSurface)
            {
                float t=(b.p.y-run.RiverSurface)/(b.p.y-next.y);
                run.Splash(Mathf.Lerp(b.p.x,next.x,t), b.radius>.18f?.52f:.30f);
            }
            return false;
        }
    }
}
