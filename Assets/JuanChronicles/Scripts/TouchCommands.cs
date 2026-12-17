using System.Collections.Generic;

namespace AntingAnting
{
    public sealed class TouchCommands
    {
        readonly Dictionary<string,int> owners = new Dictionary<string,int>();
        readonly HashSet<string> presses = new HashSet<string>();
        readonly HashSet<string> cancellations = new HashSet<string>();

        public bool Held(string action) => owners.ContainsKey(action);
        public bool Owns(string action, int pointer) => owners.TryGetValue(action, out int owner) && owner == pointer;
        public bool Take(string action) => presses.Remove(action);
        public bool TakeCancellation(string action) => cancellations.Remove(action);

        public bool Down(string action, int pointer)
        {
            if (Held(action) || owners.ContainsValue(pointer)) return false;
            owners.Add(action, pointer);
            if (action != "Move" && action != "Attack") presses.Add(action);
            return true;
        }

        public bool Up(string action, int pointer, bool canceled)
        {
            if (!Owns(action, pointer)) return false;
            owners.Remove(action);
            if (canceled)
            {
                presses.Remove(action);
                if (action == "Jump" || action == "Special") cancellations.Add(action);
            }
            return true;
        }

        public void Clear()
        {
            owners.Clear();
            presses.Clear();
            cancellations.Clear();
        }
    }
}
