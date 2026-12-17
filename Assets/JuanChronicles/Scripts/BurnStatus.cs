using System;

namespace AntingAnting
{
    public sealed class BurnStatus
    {
        public float Remaining { get; private set; }
        float period, toTick, sinceTick;
        public bool Active => Remaining > 0;

        public void Refresh(float duration, float interval)
        {
            if (duration<=0 || interval<=0) return;
            if (!Active) { period=toTick=interval; sinceTick=0; }
            Remaining=duration;
        }

        public int Advance(float delta)
        {
            float time=Math.Min(Remaining,Math.Max(0,delta));
            Remaining-=time;
            int ticks=0;
            while(time>0 && time+.000001f>=toTick)
            {
                time=Math.Max(0,time-toTick);
                ticks++;sinceTick=0;toTick=period;
            }
            toTick-=time;sinceTick+=time;
            return ticks;
        }

        public float InkStrength(bool reducedFlashes)
        {
            float pulse=reducedFlashes?0:Math.Max(0,1-sinceTick/.26f);
            return (.57f+.43f*pulse*pulse)*Math.Min(1,Remaining/.16f);
        }

        public void Clear(){Remaining=toTick=sinceTick=0;}
    }
}
