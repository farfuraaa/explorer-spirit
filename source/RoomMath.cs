using System;
using System.Collections.Generic;

namespace RoomCounter
{
    // Pure logic, no game types, so it can be tested without Rain World.
    public static class RoomMath
    {
        // Rooms you can walk to: follow the region's own connections outwards from
        // rooms we know are reachable. Rooms the region keeps in its list but never
        // links up (other slugcats' versions, for example) are never found.
        public static HashSet<int> Reachable(int[][] connections, bool[] usable, IEnumerable<int> starts)
        {
            var seen = new HashSet<int>();
            var todo = new Queue<int>();
            foreach (int s in starts)
                if (s >= 0 && s < usable.Length && usable[s] && seen.Add(s)) todo.Enqueue(s);
            while (todo.Count > 0)
            {
                int[] next = connections[todo.Dequeue()];
                if (next == null) continue;
                foreach (int n in next)
                    if (n >= 0 && n < usable.Length && usable[n] && seen.Add(n)) todo.Enqueue(n);
            }
            return seen;
        }

        // How many rooms away from the nearest start each room is.
        public static Dictionary<string, int> Distances(int[][] connections, bool[] usable, List<int> starts, Func<int, string> name)
        {
            var steps = new Dictionary<int, int>();
            var todo = new Queue<int>(starts);
            foreach (int s in starts) steps[s] = 0;
            while (todo.Count > 0)
            {
                int at = todo.Dequeue();
                foreach (int n in connections[at])
                    if (n >= 0 && n < usable.Length && usable[n] && !steps.ContainsKey(n)) { steps[n] = steps[at] + 1; todo.Enqueue(n); }
            }
            var named = new Dictionary<string, int>();
            foreach (var pair in steps) named[name(pair.Key)] = pair.Value;
            return named;
        }

        public static string CountText(string mode, int visited, int total)
        {
            if (mode == "Rooms left") return (total - visited).ToString();
            return mode == "Percentage only" ? "" : visited + " / " + total;
        }

        public static string PercentText(string mode, int visited, int total)
        {
            if (mode == "Rooms left" || mode == "Count only") return "";
            // Rounded down, so 100% only ever means every room.
            return (visited * 100 / total) + "%";
        }
    }

    public static class TrophyMath
    {
        // One trophy per dead end, but never fewer than 8 or more than 12 in a region.
        public static int HowMany(int deadEnds)
        {
            return Math.Max(8, Math.Min(12, deadEnds));
        }

        // Dead ends first; if there are fewer than wanted, top up from the other rooms.
        // The same seed always gives the same answer.
        public static List<string> Pick(List<string> deadEnds, List<string> others, int seed, int wanted)
        {
            var random = new Random(seed);
            var picked = new List<string>();
            foreach (List<string> group in new[] { deadEnds, others })
            {
                var left = new List<string>(group);
                left.Sort(StringComparer.Ordinal);
                while (left.Count > 0 && picked.Count < wanted)
                {
                    int i = random.Next(left.Count);
                    picked.Add(left[i]);
                    left.RemoveAt(i);
                }
            }
            return picked;
        }

        // Which drawing a trophy gets: random, but the same every time you come back.
        public static int Draw(int seed)
        {
            return new Random(seed ^ 0x5bd1e995).Next(1 << 20);
        }

        // Twinkle brightness, 0 to 1: a half-second flash every four seconds (40 ticks a second).
        public const int TwinkleEvery = 160, TwinkleLength = 20;
        public static float Twinkle(float tick)
        {
            float t = tick % TwinkleEvery;
            return t >= TwinkleLength ? 0f : (float)Math.Sin(Math.PI * t / TwinkleLength);
        }

        // string.GetHashCode can differ between devices, so use a fixed one.
        public static int Seed(int seed, string text)
        {
            unchecked { foreach (char c in text) seed = seed * 31 + c; }
            return seed & 0x7fffffff;
        }
    }

    // One entry per region, kept inside the normal save: "ROOMCOUNTER<dpB>TM,TM_A01,TM_A02"
    public class RoomLog
    {
        public static readonly RoomLog Visited = new RoomLog("ROOMCOUNTER");
        public static readonly RoomLog TrophyRooms = new RoomLog("ROOMTROPHIES");
        public static readonly RoomLog TrophiesFound = new RoomLog("ROOMTROPHIESFOUND");

        readonly string Key;
        RoomLog(string name) { Key = name + "<dpB>"; }

        int Find(List<string> save, string region)
        {
            string start = Key + region;
            return save.FindIndex(s => s == start || s.StartsWith(start + ",", StringComparison.Ordinal));
        }

        public List<string> Read(List<string> save, string region)
        {
            var rooms = new List<string>();
            int i = Find(save, region);
            if (i < 0) return rooms;
            string[] parts = save[i].Substring(Key.Length).Split(',');
            for (int p = 1; p < parts.Length; p++) if (parts[p].Length > 0) rooms.Add(parts[p]);
            return rooms;
        }

        public void Add(List<string> save, string region, string room)
        {
            int i = Find(save, region);
            if (i < 0) save.Add(Key + region + "," + room);
            else if (Array.IndexOf(save[i].Split(','), room) < 1) save[i] += "," + room;
        }
    }
}
