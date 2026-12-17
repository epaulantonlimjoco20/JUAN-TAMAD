using System.Threading;

namespace AntingAnting
{
    // An occurrence is its ordinal on the chronological release track, even if two markers have the same name.
    public sealed class AttackTimeline
    {
        static long serial;
        int last;
        public long Instance { get; private set; }

        public void Begin()
        {
            Instance = Interlocked.Increment(ref serial);
            last = -1;
        }

        public bool Cross(long instance, int occurrence)
        {
            if (instance != Instance || occurrence <= last) return false;
            last = occurrence;
            return true;
        }

        public bool TryRelease(long instance, float elapsed, float[] times, out int occurrence)
        {
            occurrence=last+1;
            return instance==Instance && occurrence<times.Length && elapsed+.000001f>=times[occurrence] && Cross(instance,occurrence);
        }
    }
}
