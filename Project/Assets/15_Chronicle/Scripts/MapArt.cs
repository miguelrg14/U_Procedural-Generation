// Miguel Rodríguez Gallego
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProcGen.Atlas;

namespace ProcGen.Chronicle
{
    public enum MapView { Realms, Tongues, People, Trade, Faith }

    /// <summary> What the map shows besides the year: the view and what somebody is pointing at </summary>
    public sealed class MapState
    {
        public MapView View;
        /// <summary> Screen pixels to a map unit, so that names are as big as they need to be to read </summary>
        public float Pixels = 6f;
        public Town Picked;
        /// <summary> Events whose places are joined by arrows, in order, and which of them is being told </summary>
        public List<int> Chain;
        public int Step = -1;
    }

    /// <summary> Everything drawn on the sheet: what never changes, and what stands there in one year </summary>
    public sealed class MapArt
    {
        public static readonly Rect Sheet = new Rect(-4f, -4f, Web.Wide + 8f, Web.High + 8f);
        static readonly Color Ink = new Color32(52, 36, 24, 255), Soft = new Color32(92, 68, 46, 255), Paper = new Color32(236, 222, 184, 235),
            Water = new Color32(62, 96, 120, 255), Red = new Color32(150, 40, 30, 255), Gold = new Color32(176, 128, 36, 255);
        public static readonly Color[] Pigments =
        {
            new Color32(176, 62, 48, 255), new Color32(58, 100, 150, 255), new Color32(82, 128, 66, 255), new Color32(190, 140, 40, 255), new Color32(128, 78, 134, 255),
            new Color32(44, 126, 124, 255), new Color32(196, 104, 40, 255), new Color32(150, 78, 98, 255), new Color32(104, 112, 44, 255), new Color32(84, 82, 150, 255),
            new Color32(150, 100, 62, 255), new Color32(60, 116, 98, 255), new Color32(186, 80, 122, 255), new Color32(100, 100, 108, 255),
        };

        public readonly History History;
        public readonly Pen Still = new Pen(), Moving = new Pen();
        public readonly Labels Labels = new Labels();
        readonly Writer writer;
        readonly Dictionary<long, int> preferred = new Dictionary<long, int>();
        readonly float[][] strength;
        readonly List<Vector2>[] roads;

        Vector2 At(int node) => History.Land.Web.At[node];
        public Vector2 SeatOf(int district) => At(History.Land.Districts[district].Seat);

        public MapArt(History history)
        {
            History = history;
            writer = new Writer(history);
            // How strong each realm was each year, against the most it ever was until then: its colour fades with it
            int years = history.Frames.Count;
            strength = new float[history.Realms.Count][];
            for (int r = 0; r < strength.Length; r++) strength[r] = new float[years];
            var peak = new float[history.Realms.Count];
            var now = new float[history.Realms.Count];
            for (int y = 0; y < years; y++)
            {
                var f = history.Frames[y];
                System.Array.Clear(now, 0, now.Length);
                for (int t = 0; t < f.Pop.Length; t++) { int o = f.Owner[history.Towns[t].District]; if (o >= 0) now[o] += f.Pop[t]; }
                for (int r = 0; r < strength.Length; r++) { peak[r] = Mathf.Max(peak[r], now[r]); strength[r][y] = peak[r] > 0 ? now[r] / peak[r] : 0f; }
            }
            roads = new List<Vector2>[history.Roads.Count];
            for (int i = 0; i < roads.Length; i++)
            {
                var line = new List<Vector2>();
                foreach (int n in history.Roads[i].Nodes) line.Add(At(n));
                roads[i] = Web.Soften(line, 2);
            }
        }

        // ───────────────────────────── The pictures the shader reads ─────────────────────────────

        public const int Wide = 804, High = 648;

        /// <summary> Coast, height and rain in one picture and the district of each pixel in another, a few triangles at a time </summary>
        public static IEnumerator Pictures(Land land, Color32[] field, Color32[] ids)
        {
            var web = land.Web; var world = land.World;
            for (int i = 0; i < field.Length; i++) { field[i] = new Color32(0, 0, 0, 255); ids[i] = new Color32(255, 0, 0, 255); }
            float sx = Wide / Sheet.width, sy = High / Sheet.height;
            int done = 0;
            foreach (var (a, b, c) in web.Triangles())
            {
                Vector2 A = web.At[a], B = web.At[b], C = web.At[c];
                A = new Vector2((A.x - Sheet.x) * sx, (A.y - Sheet.y) * sy);
                B = new Vector2((B.x - Sheet.x) * sx, (B.y - Sheet.y) * sy);
                C = new Vector2((C.x - Sheet.x) * sx, (C.y - Sheet.y) * sy);
                float area = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, B.x, C.x))), x1 = Mathf.Min(Wide - 1, Mathf.CeilToInt(Mathf.Max(A.x, B.x, C.x)));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, B.y, C.y))), y1 = Mathf.Min(High - 1, Mathf.CeilToInt(Mathf.Max(A.y, B.y, C.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float wb = ((px - A.x) * (C.y - A.y) - (C.x - A.x) * (py - A.y)) / area;
                        float wc = ((B.x - A.x) * (py - A.y) - (px - A.x) * (B.y - A.y)) / area;
                        float wa = 1f - wb - wc;
                        if (wa < -0.001f || wb < -0.001f || wc < -0.001f) continue;
                        float coast = wa * world.Coast[a] + wb * world.Coast[b] + wc * world.Coast[c];
                        float height = wa * world.Height[a] + wb * world.Height[b] + wc * world.Height[c];
                        float rain = wa * world.Rain[a] + wb * world.Rain[b] + wc * world.Rain[c];
                        field[y * Wide + x] = new Color32((byte)(Mathf.Clamp01(0.5f + coast / 16f) * 255f), (byte)(Mathf.Clamp01(height) * 255f), (byte)(Mathf.Clamp01(rain / 2f) * 255f), 255);
                        // The nearest corner that is land says whose pixel it is
                        int best = -1; float most = -1f;
                        if (land.Of[a] >= 0 && wa > most) { most = wa; best = a; }
                        if (land.Of[b] >= 0 && wb > most) { most = wb; best = b; }
                        if (land.Of[c] >= 0 && wc > most) best = c;
                        if (best >= 0) ids[y * Wide + x] = new Color32((byte)land.Of[best], 0, 0, 255);
                    }
                if (++done % 1500 == 0) yield return null;
            }
        }

        /// <summary> What colours each district in a year, and a number for who it is, so that borders fall between different ones </summary>
        public void Colours(int year, MapView view, Color32[] colour, byte[] owner)
        {
            var f = History.Frames[year];
            for (int d = 0; d < History.Land.Districts.Count; d++)
            {
                colour[d] = new Color32(0, 0, 0, 0); owner[d] = 0;
                int town = -1;
                // The town that stood there that year
                for (int t = 0; t < f.Pop.Length; t++) if (History.Towns[t].District == d && f.Pop[t] > 0) { town = t; break; }
                if (view == MapView.Realms)
                {
                    int r = f.Owner[d];
                    if (r < 0) continue;
                    var realm = History.Realms[r];
                    int born = year;
                    while (born > 0 && year - born < 20 && History.Frames[born - 1].Owner[d] == r) born--;
                    Color c = Pigments[realm.Color];
                    c.a = Mathf.Lerp(0.4f, 1f, strength[r][year]) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01((year - born) / 12f));
                    colour[d] = c; owner[d] = (byte)(r + 1);
                }
                else if (town >= 0)
                {
                    var t = History.Towns[town];
                    if (view == MapView.Tongues) { int k = History.PeopleOf(t, year); colour[d] = Pigments[k * 3 % Pigments.Length]; owner[d] = (byte)(k + 1); }
                    else if (view == MapView.Faith) { int k = f.Faith[town]; colour[d] = Pigments[(k * 5 + 1) % Pigments.Length]; owner[d] = (byte)(k + 1); }
                    else if (view == MapView.People)
                    {
                        float much = Mathf.Clamp01(Mathf.Log(Mathf.Max(1, f.Pop[town]) / 200f) / Mathf.Log(60f));
                        Color c = Color.Lerp(new Color(0.93f, 0.82f, 0.42f), new Color(0.62f, 0.08f, 0.06f), much); c.a = 0.35f + 0.65f * much;
                        colour[d] = c; owner[d] = (byte)(1 + (int)(much * 5f));
                    }
                }
            }
        }

        // ───────────────────────────── What never changes ─────────────────────────────

        public void DrawStill()
        {
            var steps = StillSteps();
            while (steps.MoveNext()) { }
        }

        public IEnumerator StillSteps()
        {
            var pen = Still; var web = History.Land.Web; var world = History.Land.World;
            var random = new System.Random(History.Settings.Seed * 13 + 5);
            var seats = new List<Vector2>();
            foreach (var d in History.Land.Districts) seats.Add(At(d.Seat));
            foreach (var river in world.Rivers)
            {
                var line = new List<Vector2>();
                foreach (int n in river.Nodes) line.Add(At(n));
                line = Web.Soften(line, 2);
                pen.Stroke(line, 0.08f, Mathf.Min(0.7f, 0.22f + river.Length * 0.011f), Water);
            }
            yield return null;
            // Mountains, hills and woods, from the top of the sheet down so that the nearer cover the farther
            var marks = new List<(Vector2 at, int what, float size)>();
            var order = new List<int>();
            for (int i = 0; i < web.Count; i++) if (world.Land[i] && world.Coast[i] > 1.1f) order.Add(i);
            order.Sort((a, b) => world.Height[b] != world.Height[a] ? world.Height[b].CompareTo(world.Height[a]) : a.CompareTo(b));
            yield return null;
            int looked = 0;
            foreach (int i in order)
            {
                if (++looked % 500 == 0) yield return null;
                Vector2 p = At(i);
                float h = world.Height[i];
                int what = h > 0.4f ? 0 : h > 0.27f ? 1 : world.Rain[i] > 1.05f && !world.Wet(i) ? 2 : -1;
                if (what < 0 || what == 2 && random.NextDouble() < 0.35) continue;
                float room = what == 0 ? 2.9f : what == 1 ? 2.7f : 1.45f;
                bool free = true;
                foreach (var m in marks) if ((m.at - p).sqrMagnitude < (what == 2 && m.what == 2 ? room * room : Mathf.Max(room, 1.8f) * Mathf.Max(room, 1.8f))) { free = false; break; }
                foreach (var s in seats) if ((s - p).sqrMagnitude < 3.2f) { free = false; break; }
                if (free) marks.Add((p, what, what == 0 ? 0.9f + 1.6f * h : 0.9f + (float)random.NextDouble() * 0.3f));
            }
            marks.Sort((a, b) => b.at.y.CompareTo(a.at.y));
            int drawn = 0;
            foreach (var m in marks)
            {
                if (++drawn % 300 == 0) yield return null;
                Vector2 p = m.at; float s = m.size;
                if (m.what == 0)
                {
                    Vector2 l = p + new Vector2(-1.35f, -0.5f) * s, top = p + new Vector2((float)random.NextDouble() * 0.4f - 0.2f, 1.25f) * s, r = p + new Vector2(1.35f, -0.5f) * s;
                    pen.Fill(new[] { l, top, r }, new Color(0.9f, 0.82f, 0.63f, 1f));
                    pen.Fill(new[] { top, r, p + new Vector2(0.2f, -0.5f) * s }, new Color(0.45f, 0.34f, 0.24f, 0.55f));
                    pen.Stroke(new[] { l, Vector2.Lerp(l, top, 0.55f) + Vector2.up * 0.1f, top, r }, 0.13f, 0.2f, Ink);
                    for (int k = 1; k < 4; k++) { Vector2 a = Vector2.Lerp(top, r, k / 4f); pen.Line(a, a + new Vector2(-0.3f, -0.55f) * s, 0.09f, Ink); }
                }
                else if (m.what == 1)
                {
                    var arc = new Vector2[7];
                    for (int k = 0; k < 7; k++) { float t = k / 6f; arc[k] = p + new Vector2((t - 0.5f) * 2.1f, Mathf.Sin(t * Mathf.PI) * 0.75f - 0.2f) * s; }
                    pen.Stroke(arc, 0.1f, 0.14f, Soft);
                    pen.Line(p + new Vector2(0.25f, 0.45f) * s, p + new Vector2(0.55f, -0.05f) * s, 0.09f, Soft);
                }
                else
                {
                    pen.Line(p + Vector2.down * 0.65f * s, p, 0.13f, Ink);
                    pen.Disc(p + Vector2.up * 0.18f * s, 0.55f * s, new Color(0.36f, 0.43f, 0.24f, 1f), 9);
                    pen.Ring(p + Vector2.up * 0.18f * s, 0.55f * s, 0.11f, Ink, 9);
                    pen.Disc(p + new Vector2(-0.14f, 0.34f) * s, 0.22f * s, new Color(0.6f, 0.63f, 0.36f, 1f), 6);
                }
            }
            foreach (var d in History.Land.Districts)
                if (d.Volcano) { Vector2 p = At(d.Node); pen.Fill(new[] { p + new Vector2(-1.8f, -0.9f), p + new Vector2(-0.45f, 1.5f), p + new Vector2(0.45f, 1.5f), p + new Vector2(1.8f, -0.9f) }, Soft); pen.Disc(p + new Vector2(0.3f, 2.4f), 0.55f, new Color(0.4f, 0.3f, 0.25f, 0.6f)); pen.Disc(p + new Vector2(1.1f, 3.1f), 0.75f, new Color(0.4f, 0.3f, 0.25f, 0.4f)); }
            Frame(pen);
            Compass(pen, Corner(9f), 6.5f);
        }

        static void Frame(Pen pen)
        {
            var r = new Rect(-2.4f, -2.4f, Web.Wide + 4.8f, Web.High + 4.8f);
            void Box(Rect b, float w) => pen.Stroke(new[] { new Vector2(b.xMin, b.yMin), new Vector2(b.xMax, b.yMin), new Vector2(b.xMax, b.yMax), new Vector2(b.xMin, b.yMax), new Vector2(b.xMin, b.yMin) }, w, w, Ink);
            Box(r, 0.45f);
            var o = new Rect(r.x - 0.9f, r.y - 0.9f, r.width + 1.8f, r.height + 1.8f);
            Box(o, 0.18f);
            for (float x = r.xMin; x < r.xMax - 4f; x += 8f) { pen.Line(new Vector2(x, r.yMin - 0.45f), new Vector2(x + 4f, r.yMin - 0.45f), 0.8f, Soft); pen.Line(new Vector2(x, r.yMax + 0.45f), new Vector2(x + 4f, r.yMax + 0.45f), 0.8f, Soft); }
            for (float y = r.yMin; y < r.yMax - 4f; y += 8f) { pen.Line(new Vector2(r.xMin - 0.45f, y), new Vector2(r.xMin - 0.45f, y + 4f), 0.8f, Soft); pen.Line(new Vector2(r.xMax + 0.45f, y), new Vector2(r.xMax + 0.45f, y + 4f), 0.8f, Soft); }
        }

        /// <summary> A corner of the sheet with the most sea about it, for the compass </summary>
        Vector2 Corner(float inset)
        {
            var world = History.Land.World; var web = History.Land.Web;
            Vector2 best = default; float most = float.MinValue;
            foreach (var c in new[] { new Vector2(inset, inset), new Vector2(Web.Wide - inset, Web.High - inset), new Vector2(inset, Web.High - inset), new Vector2(Web.Wide - inset, inset) })
            {
                float sea = -world.Coast[web.Nearest(c)];
                if (sea > most) { most = sea; best = c; }
            }
            compass = best;
            return best;
        }
        Vector2 compass;

        static void Compass(Pen pen, Vector2 at, float size)
        {
            pen.Ring(at, size * 0.62f, 0.14f, Soft, 40);
            pen.Ring(at, size * 0.54f, 0.08f, Soft, 40);
            for (int k = 7; k >= 0; k--)
            {
                float a = k * Mathf.PI / 4f, len = k % 2 == 0 ? size : size * 0.55f;
                Vector2 dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), side = new Vector2(dir.y, -dir.x) * size * 0.13f;
                pen.Fill(new[] { at, at + dir * len, at + side }, k == 0 ? Red : Ink);
                pen.Fill(new[] { at, at + dir * len, at - side }, k == 0 ? new Color(0.78f, 0.36f, 0.26f) : new Color(0.86f, 0.77f, 0.56f));
                pen.Line(at + dir * len, at - side, 0.08f, Ink);
            }
            Lettering.Write(pen, "N", at + Vector2.up * (size + 1.6f), 1.8f, Ink);
        }

        // ───────────────────────────── One year ─────────────────────────────

        public void Draw(int year, MapState state)
        {
            var pen = Moving;
            pen.Points.Clear(); pen.Colors.Clear(); pen.Triangles.Clear();
            Labels.Clear();
            realmNames.Clear();
            Labels.Bounds = new Rect(-1.6f, -1.6f, Web.Wide + 3.2f, Web.High + 3.2f);
            Labels.Block(new Rect(compass.x - 7f, compass.y - 7f, 14f, 16f));
            var f = History.Frames[year];
            // Names are sized in pixels, within reason
            float px = 1f / Mathf.Max(3f, state.Pixels);
            var live = new List<int>();
            for (int t = 0; t < f.Pop.Length; t++) if (f.Pop[t] > 0) live.Add(t);

            for (int i = 0; i < roads.Length; i++)
            {
                var r = History.Roads[i];
                if (r.Built > year) continue;
                bool used = f.Pop.Length > r.A && f.Pop.Length > r.B && f.Pop[r.A] > 0 && f.Pop[r.B] > 0;
                Color c = r.Sea ? Water : Soft;
                c.a = used ? Mathf.Clamp01((year - r.Built + 1) / 4f) : 0.3f;
                if (state.View == MapView.Trade && used)
                {
                    float wide = Mathf.Clamp(Mathf.Sqrt(Mathf.Sqrt((float)f.Pop[r.A] * f.Pop[r.B])) * 0.012f, 0.25f, 1.4f);
                    pen.Stroke(roads[i], wide + 0.25f, wide + 0.25f, Ink);
                    pen.Stroke(roads[i], wide, wide, r.Sea ? new Color(0.4f, 0.64f, 0.74f) : new Color(0.86f, 0.64f, 0.18f));
                }
                else if (r.Sea) pen.Dashes(roads[i], 0.4f, 0.8f, 1.2f * px, c);
                else pen.Dashes(roads[i], 1.0f, 0.55f, 1.5f * px, c);
            }
            // Ruins of what stood and stands no more
            for (int t = 0; t < f.Pop.Length; t++)
            {
                var town = History.Towns[t];
                if (f.Pop[t] > 0 || town.Abandoned < 0 || town.Abandoned > year || History.TownIn[town.District] >= 0 && History.Towns[History.TownIn[town.District]].Founded <= year) continue;
                Ruin(pen, At(town.Node), px);
                Labels.Block(Box(At(town.Node), 2f, 1.6f));
            }
            // Then towns take their room, so that no other name falls on one
            var capital = new Dictionary<int, int>();
            foreach (var realm in History.Realms)
            {
                int seat = CapitalIn(realm, year, f);
                if (seat >= 0) capital[seat] = realm.Id;
            }
            PlaceChain(state, px);
            // The names of the realms first: they lie over the towns, thin enough to see them, and keep off the arms
            if (state.View == MapView.Realms)
            {
                foreach (var pair in capital) Labels.Block(ArmsBox(History.Towns[pair.Key], f.Pop[pair.Key], px));
                RealmNames(year, f, px);
            }
            foreach (int t in live)
            {
                var town = History.Towns[t];
                Vector2 p = At(town.Node);
                int size = SizeOf(f.Pop[t]);
                Symbol(pen, p, size, town, year, px);
                float wide = (7f + 2.6f * size) * px;
                Labels.Block(new Rect(p.x - wide, p.y - 5f * px, wide * 2f, (11f + 2f * size) * px));
                if (capital.TryGetValue(t, out int realm))
                {
                    var box = ArmsBox(town, f.Pop[t], px);
                    ShieldAt(pen, History.Houses[HouseIn(History.Realms[realm], year)].ArmsSeed, box);
                    Labels.Block(box);
                }
            }
            Marks(pen, year, px);
            WriteRealms(pen, px);
            live.Sort((a, b) =>
            {
                int ca = capital.ContainsKey(a) ? 1 : 0, cb = capital.ContainsKey(b) ? 1 : 0;
                return ca != cb ? cb - ca : History.Towns[a].Founded != History.Towns[b].Founded ? History.Towns[a].Founded - History.Towns[b].Founded : a - b;
            });
            if (state.Picked != null && state.Picked.Id < f.Pop.Length && live.Remove(state.Picked.Id)) live.Insert(0, state.Picked.Id);
            var places = new List<Rect>();
            foreach (int t in live)
            {
                var town = History.Towns[t];
                bool head = capital.ContainsKey(t);
                float size = (head ? 11.5f : 9f) * px;
                string name = History.NameOf(town, year);
                Vector2 p = At(town.Node);
                float w = Lettering.Width(name) * size + 3f * px, h = size * 1.45f, gap = 9f * px;
                places.Clear();
                places.Add(new Rect(p.x - w / 2, p.y - gap - h, w, h));
                places.Add(new Rect(p.x + gap, p.y - h / 2, w, h));
                places.Add(new Rect(p.x - gap - w, p.y - h / 2, w, h));
                places.Add(new Rect(p.x - w / 2, p.y + (head ? 24f : 9f) * px, w, h));
                long key = t;
                preferred.TryGetValue(key, out int first);
                if (first > 0) (places[0], places[first]) = (places[first], places[0]);
                int put = Labels.Place(name, places);
                if (put < 0) continue;
                preferred[key] = put == 0 ? first : put == first ? 0 : put;
                Lettering.Write(pen, name, places[put].center, size, Ink, weight: 0.17f, halo: Paper);
            }
            if (state.Picked != null && state.Picked.Id < f.Pop.Length) { Vector2 p = At(state.Picked.Node); pen.Ring(p, 12f * px, 2f * px, Red, 32); }
            RiverNames(pen, year, px);
            SeaName(pen, px);
            Chain(pen, state, px);
        }

        static int SizeOf(int pop) => pop > 8000 ? 3 : pop > 3000 ? 2 : pop > 1000 ? 1 : 0;

        Rect ArmsBox(Town town, int pop, float px) { Vector2 p = At(town.Node); return new Rect(p.x - 7.5f * px, p.y + (8f + 2f * SizeOf(pop)) * px, 15f * px, 18f * px); }

        static Rect Box(Vector2 at, float w, float h) => new Rect(at.x - w / 2, at.y - h / 2, w, h);

        int CapitalIn(Realm realm, int year, Frame f)
        {
            if (realm.Founded > year) return -1;
            int best = -1;
            if (realm.Capital < f.Pop.Length && f.Pop[realm.Capital] > 0 && f.Owner[History.Towns[realm.Capital].District] == realm.Id) return realm.Capital;
            for (int t = 0; t < f.Pop.Length; t++) if (f.Pop[t] > 0 && f.Owner[History.Towns[t].District] == realm.Id && (best < 0 || f.Pop[t] > f.Pop[best])) best = t;
            return best;
        }

        /// <summary> The house that held the crown of a realm in a year </summary>
        public int HouseIn(Realm realm, int year)
        {
            int house = History.Persons[realm.Rulers[0]].House;
            foreach (int id in realm.Rulers)
                foreach (var reign in History.Persons[id].Reigns)
                    if (reign.realm == realm.Id && reign.from <= year) house = History.Persons[id].House;
            return house;
        }

        public static void ShieldAt(Pen pen, int seed, Rect box)
        {
            var arms = new Arms(seed);
            const int across = 8, down = 10;
            var outline = new[] { new Vector2(box.xMin, box.yMax), new Vector2(box.xMax, box.yMax), new Vector2(box.xMax, box.center.y), new Vector2(box.center.x + box.width * 0.3f, box.yMin + box.height * 0.14f), new Vector2(box.center.x, box.yMin), new Vector2(box.center.x - box.width * 0.3f, box.yMin + box.height * 0.14f), new Vector2(box.xMin, box.center.y), new Vector2(box.xMin, box.yMax) };
            for (int j = 0; j < down; j++)
                for (int i = 0; i < across; i++)
                {
                    float x = (i + 0.5f) / across - 0.5f, y = ((j + 0.5f) / down - 0.5f) * 1.2f;
                    if (!Arms.Inside(x * 0.96f, y * 0.96f)) continue;
                    var cell = new Rect(box.x + box.width * i / across, box.y + box.height * j / down, box.width / across, box.height / down);
                    pen.Fill(new[] { new Vector2(cell.xMin, cell.yMin), new Vector2(cell.xMax, cell.yMin), new Vector2(cell.xMax, cell.yMax), new Vector2(cell.xMin, cell.yMax) }, arms.At(x, y));
                }
            pen.Stroke(outline, box.width * 0.11f, box.width * 0.11f, Ink);
        }

        void Symbol(Pen pen, Vector2 p, int size, Town town, int year, float px)
        {
            Color wall = new Color(0.94f, 0.87f, 0.68f), roof = Red;
            bool Built(int ev) => ev >= 0 && History.Events[ev].Year <= year;
            void House(Vector2 at, float w)
            {
                var body = new[] { at + new Vector2(-w, -w * 0.7f), at + new Vector2(w, -w * 0.7f), at + new Vector2(w, w * 0.3f), at + new Vector2(-w, w * 0.3f) };
                pen.Fill(body, wall);
                pen.Stroke(new[] { body[0], body[1], body[2], body[3], body[0] }, px, px, Ink);
                pen.Fill(new[] { at + new Vector2(-w * 1.3f, w * 0.3f), at + new Vector2(0f, w * 1.3f), at + new Vector2(w * 1.3f, w * 0.3f) }, roof);
            }
            if (Built(town.Walls)) { pen.Ring(p, (7f + 2f * size) * px, 1.8f * px, Ink, 14); for (int k = 0; k < 7; k++) { float a = k * Mathf.PI * 2f / 7f + 0.3f; pen.Disc(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (7f + 2f * size) * px, 1.6f * px, Ink, 6); } }
            if (size == 0) { pen.Disc(p, 3f * px, wall, 10); pen.Ring(p, 3f * px, 1.3f * px, Ink, 10); }
            else if (size == 1) House(p, 3.4f * px);
            else if (size == 2) { House(p + new Vector2(-3.5f, -1f) * px, 3f * px); House(p + new Vector2(3.5f, 0.5f) * px, 3.2f * px); }
            else { House(p + new Vector2(-5f, -1.5f) * px, 3f * px); House(p + new Vector2(5f, -1f) * px, 3f * px); House(p + new Vector2(0f, 1.5f) * px, 4f * px); }
            if (Built(town.Tower)) { Vector2 b = p + new Vector2(6f + size, 0f) * px; pen.Line(b + Vector2.down * 4f * px, b + Vector2.up * 6f * px, 3f * px, Ink); pen.Fill(new[] { b + new Vector2(-2.5f, 6f) * px, b + new Vector2(0f, 10f) * px, b + new Vector2(2.5f, 6f) * px }, roof); }
            if (Built(town.Temple)) { Vector2 b = p + new Vector2(-6f - size, 1f) * px; pen.Line(b + Vector2.down * 4f * px, b + Vector2.up * 5f * px, 2.2f * px, Gold); pen.Line(b + new Vector2(-2.5f, 2.5f) * px, b + new Vector2(2.5f, 2.5f) * px, 1.6f * px, Gold); }
            // A bridge only shows while it stands: the last flood may have carried it off
            if (town.Bridge >= 0 && Built(town.Bridge)) { var arc = new[] { p + new Vector2(-6f, -7f) * px, p + new Vector2(-3f, -4.5f) * px, p + new Vector2(3f, -4.5f) * px, p + new Vector2(6f, -7f) * px }; pen.Stroke(arc, 2f * px, 2f * px, Ink); }
        }

        static void Ruin(Pen pen, Vector2 p, float px)
        {
            pen.Stroke(new[] { p + new Vector2(-6f, -3f) * px, p + new Vector2(-6f, 4f) * px, p + new Vector2(-3.5f, 2f) * px, p + new Vector2(-2.5f, -3f) * px }, 1.6f * px, 1.6f * px, Soft);
            pen.Stroke(new[] { p + new Vector2(1f, -3f) * px, p + new Vector2(2f, 6f) * px, p + new Vector2(4.5f, 3f) * px, p + new Vector2(5f, -3f) * px }, 1.6f * px, 1.6f * px, Soft);
            pen.Line(p + new Vector2(-8f, -3.5f) * px, p + new Vector2(8f, -3.5f) * px, 1.3f * px, Soft);
        }

        /// <summary> What happened lately, marked where it happened </summary>
        void Marks(Pen pen, int year, float px)
        {
            var seen = new HashSet<int>();
            for (int i = History.Frames[year].Events - 1; i >= 0; i--)
            {
                var e = History.Events[i];
                if (year - e.Year > 3) break;
                if (e.District < 0) continue;
                bool siege = e.Kind == Kind.Taken || e.Kind == Kind.Battle;
                if (!siege && e.Kind != Kind.Plague && e.Kind != Kind.Fire && e.Kind != Kind.Flood && e.Kind != Kind.Eruption) continue;
                if (!seen.Add(e.District)) continue;
                Vector2 p = SeatOf(e.District) + new Vector2(-11f, 9f) * px;
                Color fade = Color.white; fade.a = 1f - (year - e.Year) * 0.22f;
                Labels.Block(Box(p, 14f * px, 14f * px));
                pen.Disc(p, 7f * px, Paper * fade, 16);
                pen.Ring(p, 7f * px, px, Ink * fade, 16);
                if (siege)
                    foreach (int s in new[] { -1, 1 })
                    {
                        pen.Line(p + new Vector2(-4f * s, -4f) * px, p + new Vector2(4f * s, 4.5f) * px, 1.5f * px, (e.Kind == Kind.Taken ? Red : Ink) * fade);
                        pen.Line(p + new Vector2(-4.5f * s, -1.5f) * px, p + new Vector2(-1.5f * s, -4.5f) * px, 1.3f * px, Ink * fade);
                    }
                else if (e.Kind == Kind.Plague) { pen.Line(p + Vector2.down * 4.5f * px, p + Vector2.up * 4.5f * px, 2.4f * px, Ink * fade); pen.Line(p + new Vector2(-3.5f, 1f) * px, p + new Vector2(3.5f, 1f) * px, 2.4f * px, Ink * fade); }
                else if (e.Kind == Kind.Flood) { for (int k = -1; k < 2; k++) pen.Stroke(new[] { p + new Vector2(-5f, k * 3f) * px, p + new Vector2(-2f, k * 3f + 1.5f) * px, p + new Vector2(1f, k * 3f) * px, p + new Vector2(4.5f, k * 3f + 1.5f) * px }, px, px, Water * fade); }
                else pen.Fill(new[] { p + new Vector2(0f, -4.5f) * px, p + new Vector2(3.5f, -1f) * px, p + new Vector2(0.5f, 5f) * px, p + new Vector2(-1f, 1f) * px, p + new Vector2(-3.5f, -1f) * px }, Red * fade);
            }
        }

        readonly List<(string name, Vector2 at, float size, Color ink)> realmNames = new List<(string, Vector2, float, Color)>();

        void WriteRealms(Pen pen, float px)
        {
            foreach (var (name, at, size, ink) in realmNames)
                Lettering.Write(pen, name, at, size, ink, space: 0.5f, weight: 0.16f, halo: new Color(Paper.r, Paper.g, Paper.b, 0.55f));
        }

        void RealmNames(int year, Frame f, float px)
        {
            var sum = new Vector2[History.Realms.Count]; var count = new int[History.Realms.Count];
            for (int d = 0; d < f.Owner.Length; d++) if (f.Owner[d] >= 0) { sum[f.Owner[d]] += SeatOf(d); count[f.Owner[d]]++; }
            var order = new List<int>();
            for (int r = 0; r < count.Length; r++) if (count[r] > 0) order.Add(r);
            order.Sort((a, b) => count[b] != count[a] ? count[b] - count[a] : a - b);
            var places = new List<Rect>();
            var spots = new List<(float d, Vector2 p)>();
            foreach (int r in order)
            {
                Vector2 middle = sum[r] / count[r];
                string name = History.NameOf(History.Realms[r], year).ToUpperInvariant();
                float size = Mathf.Min(2.2f, 0.9f + 0.18f * Mathf.Sqrt(count[r])) * 9f * px;
                const float space = 0.5f;
                float w = Lettering.Width(name, space) * size + 3f * px, h = size * 1.3f;
                // Only on ground of their own, as near the middle of it as there is room
                spots.Clear();
                for (int d = 0; d < f.Owner.Length; d++)
                    if (f.Owner[d] == r)
                        foreach (float up in new[] { 0f, 2.5f, -2.5f }) { Vector2 p = SeatOf(d) + Vector2.up * up; spots.Add(((p - middle).sqrMagnitude, p)); }
                spots.Sort((a, b) => a.d.CompareTo(b.d));
                places.Clear();
                foreach (var (_, p) in spots) places.Add(new Rect(p.x - w / 2, p.y - h / 2, w, h));
                int put = Labels.Place(name, places);
                if (put < 0) continue;
                realmNames.Add((name, places[put].center, size, Color.Lerp(Pigments[History.Realms[r].Color], Ink, 0.72f) * new Color(1f, 1f, 1f, 0.92f)));
            }
        }

        static readonly float[] Along = { 0.5f, 0.38f, 0.62f, 0.26f, 0.74f, 0.86f };

        /// <summary> Each long river by its name, beside some stretch of it where there is room </summary>
        void RiverNames(Pen pen, int year, float px)
        {
            var places = new List<Rect>();
            foreach (var stream in History.Streams)
            {
                string name = History.NameOf(stream, year);
                float size = 8.5f * px, w = Lettering.Width(name) * size + 3f * px, h = size * 1.45f;
                places.Clear();
                foreach (float a in Along)
                {
                    Vector2 p = At(stream.Nodes[(int)(a * (stream.Nodes.Count - 1))]);
                    places.Add(new Rect(p.x + 4f * px, p.y - h / 2, w, h));
                    places.Add(new Rect(p.x - 4f * px - w, p.y - h / 2, w, h));
                }
                int put = Labels.Place(name, places);
                if (put >= 0) Lettering.Write(pen, name, places[put].center, size, Color.Lerp(Water, Ink, 0.45f), halo: Paper);
            }
        }

        List<Rect> seaSpots; float seaFor;

        void SeaName(Pen pen, float px)
        {
            var world = History.Land.World;
            string name = "THE " + History.Folk[0].ToUpperInvariant() + " SEA";
            float size = 12f * px, w = Lettering.Width(name, 0.5f) * size + 2f, h = size * 1.4f;
            if (seaSpots == null || Mathf.Abs(px - seaFor) > seaFor * 0.08f)
            {
            seaFor = px;
            var spots = new List<(float d, Vector2 p)>();
            for (float y = 4f; y < Web.High - 3f; y += 3f)
                for (float x = 4f; x < Web.Wide - 3f; x += 4f)
                {
                    bool sea = true;
                    for (float dx = -w / 2; dx <= w / 2 && sea; dx += 3f) sea = world.Coast[History.Land.Web.Nearest(new Vector2(x + dx, y))] < -1.5f;
                    if (sea) spots.Add((y, new Vector2(x, y)));
                }
            spots.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.p.x.CompareTo(b.p.x));
            seaSpots = new List<Rect>();
            foreach (var (_, p) in spots) seaSpots.Add(new Rect(p.x - w / 2, p.y - h / 2, w, h));
            }
            var places = seaSpots;
            int put = Labels.Place(name, places);
            if (put >= 0) Lettering.Write(pen, name, places[put].center, size, Water, space: 0.5f);
        }

        /// <summary> Arrows from cause to effect, numbered </summary>
        readonly List<Vector2> at = new List<Vector2>();

        /// <summary> Where the number of each link of a chain goes. Several in one place stand side by side </summary>
        void PlaceChain(MapState state, float px)
        {
            at.Clear();
            if (state.Chain == null) return;
            foreach (int id in state.Chain)
            {
                var e = History.Events[id];
                Vector2 p = (e.District >= 0 ? SeatOf(e.District) : at.Count > 0 ? at[at.Count - 1] : SeatOf(0)) + new Vector2(-15f, 13f) * px;
                Vector2 put = p;
                for (int k = 1; k < 24 && at.Exists(q => (q - put).sqrMagnitude < 290f * px * px); k++) put = p + new Vector2((k % 4) * 19f, (k / 4) * 19f) * px;
                at.Add(put);
            }
            int upTo = state.Step < 0 ? at.Count : Mathf.Min(state.Step + 1, at.Count);
            for (int i = 0; i < upTo; i++) Labels.Block(Box(at[i], 19f * px, 19f * px));
        }

        void Chain(Pen pen, MapState state, float px)
        {
            if (state.Chain == null) return;
            int shown = state.Step < 0 ? at.Count : Mathf.Min(state.Step + 1, at.Count);
            for (int i = 1; i < shown; i++)
            {
                Vector2 a = at[i - 1], b = at[i], d = b - a;
                if (d.magnitude < 16f * px) continue;
                Vector2 dir = d.normalized, side = new Vector2(-dir.y, dir.x), mid = (a + b) / 2 + side * d.magnitude * 0.15f;
                var curve = new List<Vector2>();
                for (int k = 0; k <= 16; k++) { float t = k / 16f; curve.Add(Vector2.Lerp(Vector2.Lerp(a, mid, t), Vector2.Lerp(mid, b, t), t)); }
                pen.Stroke(curve, 4f * px, 4f * px, Paper);
                pen.Dashes(curve, 7f * px, 3f * px, 2.2f * px, Red);
                Vector2 end = (b - mid).normalized, across = new Vector2(-end.y, end.x), tip = b - end * 9f * px;
                pen.Fill(new[] { tip, tip - end * 9f * px + across * 5f * px, tip - end * 9f * px - across * 5f * px }, Red);
            }
            for (int i = 0; i < shown; i++)
            {
                bool now = state.Step == i;
                float r = (now ? 11f : 8.5f) * px;
                pen.Disc(at[i], r, now ? Red : Paper, 20);
                pen.Ring(at[i], r, 1.6f * px, now ? Paper : Red, 20);
                Lettering.Write(pen, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), at[i], r * 1.05f, now ? Paper : Ink, weight: 0.2f);
            }
        }
    }
}
