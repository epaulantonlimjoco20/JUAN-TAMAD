using System;

namespace AntingAnting
{
    public enum BossLife { First, Collapse, Revival, Eclipse, FinalDeath, Disappearance, Finished }

    public sealed class BossLives
    {
        readonly int eclipseHealth;
        public BossLife State {get;private set;} = BossLife.First;
        public int Health {get;private set;}
        public BossLives(int first,int eclipse)
        {
            if(first<=0 || eclipse<=0)throw new ArgumentOutOfRangeException();
            Health=first; eclipseHealth=eclipse;
        }

        public void Hit(int damage)
        {
            if(damage<=0 || (State!=BossLife.First && State!=BossLife.Eclipse))return;
            Health=Math.Max(0,Health-damage);
            if(Health==0)State=State==BossLife.First?BossLife.Collapse:BossLife.FinalDeath;
        }

        public bool Complete(BossLife expected)
        {
            if(State!=expected)return false;
            switch(State)
            {
                case BossLife.Collapse: State=BossLife.Revival; break;
                case BossLife.Revival: Health=eclipseHealth; State=BossLife.Eclipse; break;
                case BossLife.FinalDeath: State=BossLife.Disappearance; break;
                case BossLife.Disappearance: State=BossLife.Finished; break;
                default: return false;
            }
            return true;
        }
    }
}
