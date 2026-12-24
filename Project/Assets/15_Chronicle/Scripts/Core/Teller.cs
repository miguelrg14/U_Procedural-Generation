// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace ProcGen.Chronicle
{
    public sealed class Story { public string Title; public List<int> Steps; public float Score; }

    /// <summary> Walks the causes: back from one event to say why, and along the richest chains to find what is worth telling </summary>
    public static class Teller
    {
        /// <summary> The event and what led to it, oldest first: at each step the main cause </summary>
        public static List<int> Why(History h, int id, int most = 8)
        {
            var chain = new List<int>();
            for (int at = id; at >= 0 && chain.Count < most; at = h.Events[at].Causes.Count > 0 ? h.Events[at].Causes[0] : -1) chain.Add(at);
            chain.Reverse();
            return chain;
        }

        public static float Weight(Event e) => e.Kind switch
        {
            Kind.Fallen => 9f, Kind.Restored => 10f, Kind.Found => 7f, Kind.Lost => 5f, Kind.Looted => 5f, Kind.Taken => e.M == 1 ? 6f : 4f, Kind.War => 4f,
            Kind.Usurped => 3.5f, Kind.Revolt => 6f, Kind.Plague => 4f, Kind.Eruption => 5f, Kind.Faith => 4f, Kind.Converted => 3.5f, Kind.Crowned => 3f,
            Kind.Death => (Fate)e.N == Fate.Battle ? 6f : (Fate)e.N == Fate.Plague ? 4f : 0.3f, Kind.Marriage => 2f, Kind.Made => 2f, Kind.Peace => 1.5f,
            Kind.Succession => 0.3f, Kind.Abandoned => 2.5f, Kind.Battle => 1.5f, _ => 0.5f,
        };

        static float Link(Event a, Event b)
        {
            float s = 0f;
            if (b.Kind == Kind.Death && ((Fate)b.N == Fate.Age || (Fate)b.N == Fate.Sickness)) s -= 9f;
            if (b.Kind == Kind.Succession || b.Kind == Kind.Passed) s -= 1.5f;
            if (a.Thing >= 0 && a.Thing == b.Thing) s += 3f;
            if (a.A >= 0 && (a.A == b.A || a.A == b.B || a.A == b.Late)) s += 1.5f;
            if (a.B >= 0 && (a.B == b.A || a.B == b.B)) s += 1f;
            if (a.Town >= 0 && a.Town == b.Town) s += 1f;
            if (a.Realm >= 0 && (a.Realm == b.Realm || a.Realm == b.Realm2)) s += 1f;
            // The same sort of thing twice running makes a dull tale
            if (a.Kind == b.Kind) s -= a.Kind == Kind.Taken ? 3f : 5f;
            return s;
        }

        /// <summary> The most eventful chains of 5 to 8 causes, the best first and each one mostly new </summary>
        public static List<Story> Stories(History h, int want = 8, int shortest = 5, int longest = 8)
        {
            int n = h.Events.Count;
            var best = new float[longest + 1, n]; var from = new int[longest + 1, n];
            for (int i = 0; i < n; i++)
            {
                var e = h.Events[i];
                for (int len = 1; len <= longest; len++) { best[len, i] = float.MinValue; from[len, i] = -1; }
                best[1, i] = Weight(e);
                foreach (int c in e.Causes)
                    for (int len = 2; len <= longest; len++)
                    {
                        if (best[len - 1, c] == float.MinValue) continue;
                        float s = best[len - 1, c] + Weight(e) + Link(h.Events[c], e);
                        if (s > best[len, i]) { best[len, i] = s; from[len, i] = c; }
                    }
            }
            var ends = new List<(float score, int len, int id)>();
            for (int i = 0; i < n; i++)
                for (int len = shortest; len <= longest; len++)
                    if (best[len, i] > float.MinValue) ends.Add((best[len, i] / len + 0.15f * len + 0.25f * Weight(h.Events[i]), len, i));
            ends.Sort((a, b) => a.score != b.score ? b.score.CompareTo(a.score) : a.id != b.id ? a.id.CompareTo(b.id) : a.len.CompareTo(b.len));
            var stories = new List<Story>();
            var told = new HashSet<int>();
            var titles = new Dictionary<string, int>();
            var exact = new HashSet<string>();
            foreach (var end in ends)
            {
                if (stories.Count >= want) break;
                var steps = new List<int>();
                for (int at = end.id, len = end.len; at >= 0; at = from[len--, at]) steps.Add(at);
                steps.Reverse();
                int again = 0;
                foreach (int s in steps) if (told.Contains(s)) again++;
                if (again * 3 > steps.Count) continue;
                string title = Title(h, steps);
                // No more than two of a kind, so that asking again brings something else
                titles.TryGetValue(title.Substring(0, 6), out int same);
                if (same >= 2 || !exact.Add(title)) continue;
                titles[title.Substring(0, 6)] = same + 1;
                foreach (int s in steps) told.Add(s);
                stories.Add(new Story { Title = title, Steps = steps, Score = end.score });
            }
            return stories;
        }

        static string Title(History h, List<int> steps)
        {
            var w = new Writer(h);
            Event lost = null; Event fallen = null, restored = null, revenge = null, war = null;
            foreach (int s in steps)
            {
                var e = h.Events[s];
                if (e.Kind == Kind.Lost) lost = e;
                if (e.Kind == Kind.Found && lost != null && lost.Thing == e.Thing) return "Lost and found: " + w.Name(h.Things[e.Thing]);
                if (e.Kind == Kind.Fallen) fallen = e;
                if (e.Kind == Kind.Restored) restored = e;
                if (e.Kind == Kind.War) { war = e; if ((Motive)e.M == Motive.Revenge) revenge = e; }
            }
            if (restored != null) return "The return of " + h.NameOf(h.Realms[restored.Realm], restored.Year);
            if (fallen != null) return "The rise and fall of " + h.NameOf(h.Realms[fallen.Realm], fallen.Year);
            if (revenge != null) return "Revenge upon " + h.NameOf(h.Realms[revenge.Realm2], revenge.Year);
            var last = h.Events[steps[steps.Count - 1]];
            if (last.Thing >= 0) return "The travels of " + w.Name(h.Things[last.Thing]);
            if (war != null) return "The war for " + h.NameOf(h.Realms[war.Realm2], war.Year);
            int town = last.Town >= 0 ? last.Town : h.Events[steps[0]].Town;
            return town >= 0 ? "The fortunes of " + h.NameOf(h.Towns[town], last.Year) : "A chain of years";
        }
    }
}
