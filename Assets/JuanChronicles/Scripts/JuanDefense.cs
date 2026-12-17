using System;

namespace AntingAnting
{
    public enum HitResult { Ignored, Blocked, Hurt, Defeated }

    public sealed class JuanDefense
    {
        long? blocked;
        readonly float hitWindow;
        public int Health {get;private set;}
        public float Shield {get;private set;}
        public float Invulnerability {get;private set;}
        public JuanDefense(int hp,float window){Health=hp;hitWindow=window;}
        public bool HealOne(int maximum)
        {
            if(Health<=0 || Health>=maximum)return false;
            Health++;
            return true;
        }
        public void RaiseShield(float seconds){if(Health>0)Shield=seconds;}
        public bool Tick(float dt)
        {
            bool wasActive=Shield>0;
            Shield=Math.Max(0,Shield-dt);
            Invulnerability=Math.Max(0,Invulnerability-dt);
            return wasActive && Shield==0;
        }
        public HitResult Receive(long attack,int damage,bool dodging,bool lethalFall)
        {
            if(Health==0 || damage<=0 || (!lethalFall && (blocked==attack || Invulnerability>0 || dodging)))return HitResult.Ignored;
            if(Shield>0 && !lethalFall)
            {
                blocked=attack;Shield=0;Invulnerability=.18f;
                return HitResult.Blocked;
            }
            Health=lethalFall?0:Math.Max(0,Health-damage);Invulnerability=hitWindow;
            if(Health>0)return HitResult.Hurt;
            Shield=0;return HitResult.Defeated;
        }
    }
}
