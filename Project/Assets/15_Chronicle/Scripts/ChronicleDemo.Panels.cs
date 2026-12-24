// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using ProcGen.Shared;

namespace ProcGen.Chronicle
{
    /// <summary> What is read: the panel with its pages, the line of the years, the stories and the family trees </summary>
    public partial class ChronicleDemo
    {
        static readonly string[] Views = { "Realms", "Tongues", "People", "Trade", "Faith" };
        static readonly string[] Tabs = { "World", "Chronicle", "Page" };
        int tab;
        (Page page, int id) selected = (Page.None, -1);
        Story story; int storyIndex, storyAt; float storyClock; bool storyRuns = true;
        List<int> why;
        int tree = -1;
        float topBox;
        readonly List<Rect> boxes = new List<Rect>();
        bool everything;

        GUIStyle box, title, small, body, link, button, centred, paperName, paperSmall;
        float styled = -1f;
        readonly Dictionary<string, float> widths = new Dictionary<string, float>();
        readonly Dictionary<int, Texture2D> shields = new Dictionary<int, Texture2D>();
        readonly ChartSeries people = new ChartSeries(new Color32(240, 190, 90, 255), 700), realms = new ChartSeries(new Color32(96, 190, 235, 255), 700);
        readonly ChartSeries[] one = new ChartSeries[1];
        List<List<Span>> log; int logYear = -1; bool logAll;
        Family family; (int, float, float) familyOf;
        /// <summary> What the panel shows is only changed between two frames of the interface, or its two passes would not agree </summary>
        (int tab, Page page, int id, bool ready) held;

        void ForgetText() { log = null; logYear = -1; widths.Clear(); }

        void FillChart()
        {
            people.Clear(); realms.Clear();
            var frames = world.History.Frames;
            for (int y = 1; y < frames.Count; y++) { people.Add(y, frames[y].Total); realms.Add(y, frames[y].Realms); }
        }

        void Styles()
        {
            float s = PanelGUI.Scale;
            if (box != null && box.normal.background != null && Mathf.Approximately(s, styled)) return;
            styled = s; widths.Clear();
            box = LabSkin.PanelStyle(s, Mathf.RoundToInt(12 * s));
            title = LabSkin.Label(19, s, FontStyle.Bold, Color.white);
            small = LabSkin.Label(14, s, FontStyle.Normal, new Color32(176, 184, 204, 255));
            body = LabSkin.Label(16, s, FontStyle.Normal, LabSkin.Text);
            body.wordWrap = false; body.padding = new RectOffset(); body.margin = new RectOffset();
            link = new GUIStyle(body) { normal = { textColor = new Color32(128, 205, 240, 255) }, hover = { textColor = Color.white } };
            button = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(15, s) };
            centred = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            var ink = new Color32(48, 32, 20, 255);
            paperName = LabSkin.Label(15, s, FontStyle.Bold, ink);
            paperSmall = LabSkin.Label(13, s, FontStyle.Normal, ink);
            paperName.wordWrap = paperSmall.wordWrap = false;
            paperName.padding = paperSmall.padding = new RectOffset();
            paperName.margin = paperSmall.margin = new RectOffset();
            paperName.clipping = paperSmall.clipping = TextClipping.Clip;
        }

        bool OverGui(Vector2 mouse)
        {
            var p = new Vector2(mouse.x, Screen.height - mouse.y);
            foreach (var r in boxes) if (r.Contains(p)) return true;
            return p.x < PanelGUI.LeftInset;
        }

        // ───────────────────────────── Sentences with names that can be clicked ─────────────────────────────

        float WidthOf(string word)
        {
            if (!widths.TryGetValue(word, out float w)) widths[word] = w = body.CalcSize(new GUIContent(word)).x;
            return w;
        }

        /// <summary> Lays the words of a sentence in lines of a width. Returns the height; draws if asked to </summary>
        float Flow(List<Span> spans, float x0, float y0, float width, bool draw)
        {
            float line = Mathf.Ceil(body.fontSize * 1.38f), space = body.fontSize * 0.3f, x = 0f, y = 0f;
            bool glued = true;
            foreach (var span in spans)
            {
                var text = span.Text;
                int at = 0;
                while (at < text.Length)
                {
                    if (text[at] == ' ') { x += space; at++; glued = false; continue; }
                    int end = text.IndexOf(' ', at);
                    if (end < 0) end = text.Length;
                    string word = text.Substring(at, end - at);
                    float w = WidthOf(word);
                    // Punctuation stays with the word before it
                    bool stays = glued && (word[0] == '.' || word[0] == ',' || word[0] == ';');
                    if (x > 0f && x + w > width && !stays) { x = 0f; y += line; }
                    if (draw)
                    {
                        var r = new Rect(x0 + x, y0 + y, w + 2f, line);
                        if (span.Page == Page.None) GUI.Label(r, word, body);
                        else if (GUI.Button(r, word, link)) Follow(span);
                    }
                    x += w; at = end; glued = true;
                }
            }
            return y + line;
        }

        void Sentence(List<Span> spans, float width)
        {
            float h = Flow(spans, 0, 0, width, false);
            var r = GUILayoutUtility.GetRect(width, h, GUILayout.Width(width), GUILayout.Height(h));
            Flow(spans, r.x, r.y, width, true);
        }

        /// <summary> "137  Sentence.  why?" </summary>
        List<Span> Dated(Event e, bool ask = true)
        {
            var list = new List<Span> { new Span(e.Year.ToString(), Page.Year, e.Year), new Span("  ") };
            list.AddRange(world.Writer.Sentence(e));
            if (ask && e.Causes.Count > 0) { list.Add(new Span(" ")); list.Add(new Span("why?", Page.Why, e.Id)); }
            return list;
        }

        void Follow(Span span)
        {
            if (span.Page == Page.Why) AskWhy(span.Id);
            else if (span.Page == Page.Year) { playing = false; goal = span.Id; }
            else Open(span.Page, span.Id);
        }

        void Open(Page page, int id)
        {
            selected = (page, id);
            tab = 2; dirty = true;
            state.Picked = page == Page.Town ? world.History.Towns[id] : null;
            if (tree >= 0 && page == Page.Person) tree = id;
        }

        void AskWhy(int id)
        {
            why = Teller.Why(world.History, id);
            story = null; tree = -1; playing = false;
            state.Chain = why; state.Step = -1;
            focusWant = 1f;
            goal = world.History.Events[id].Year;
            dirty = true;
        }

        // ───────────────────────────── Stories ─────────────────────────────

        void Tell(int which)
        {
            if (world.Stories.Count == 0) return;
            storyIndex = which % world.Stories.Count;
            story = world.Stories[storyIndex];
            why = null; tree = -1; playing = false; storyRuns = true;
            state.Chain = story.Steps; state.View = MapView.Realms;
            focusAt = MapArt.Sheet.center; focus = focusAt;
            Go(0);
        }

        void Go(int step)
        {
            if (story == null) return;
            storyAt = Mathf.Clamp(step, 0, story.Steps.Count - 1);
            var e = world.History.Events[story.Steps[storyAt]];
            state.Step = storyAt;
            goal = e.Year;
            // The town the step is about is named first and ringed
            state.Picked = e.Town >= 0 ? world.History.Towns[e.Town] : null;
            if (e.District >= 0) focusAt = world.Art.SeatOf(e.District);
            focusWant = 1.9f;
            storyClock = 0f; dirty = true;
        }

        void CloseStory()
        {
            story = null; why = null; state.Chain = null; state.Step = -1; state.Picked = null; focusWant = 1f; dirty = true;
        }

        void Story()
        {
            if (story == null || !storyRuns || goal >= 0f) return;
            storyClock += Time.deltaTime;
            if (storyClock < 6.5f) return;
            if (storyAt + 1 < story.Steps.Count) Go(storyAt + 1);
            else storyRuns = false;
        }

        // ───────────────────────────── The screen ─────────────────────────────

        void OnGUI()
        {
            PanelGUI.Begin();
            Styles();
            float s = PanelGUI.Scale;
            float inner = Mathf.Min(PanelGUI.ReferenceWidth * s, Screen.width - 24 * s) - 32 * s - 12 * s;
            if (UnityEngine.Event.current.type == EventType.Layout || !held.ready) held = (tab, selected.page, selected.id, world != null);
            PanelGUI.Title("Chronicle", "A land with a past: ask it why");
            int chosen = PanelGUI.Toolbar(held.tab, Tabs);
            if (chosen != held.tab) tab = chosen;
            if (!held.ready) PanelGUI.Muted($"{stage}…");
            else if (held.tab == 0) WorldTab();
            else if (held.tab == 1) ChronicleTab(inner);
            else PageTab(inner);
            PanelGUI.End();

            if (UnityEngine.Event.current.type == EventType.Repaint)
            {
                boxes.Clear();
                boxes.Add(new Rect(Screen.width - PanelGUI.ScreenWidth, 0, PanelGUI.ScreenWidth, Screen.height));
            }
            float left = PanelGUI.LeftInset + 8 * s, right = Screen.width - PanelGUI.ScreenWidth - 4 * s;
            if (making != null) Waiting(left, right, s);
            if (world == null) return;
            // Clear of the Menu and Help buttons when the help is closed
            Timeline(PanelGUI.LeftInset > 0 ? left : 260 * s, right, s);
            if (tree >= 0) { Tree(new Rect(left, 8 * s, right - left, Screen.height - 122 * s), s); return; }
            float high = 0f;
            if (story != null) high = StoryBox(left, right - left, s);
            else if (why != null) high = WhyBox(left, right - left, s);
            if (UnityEngine.Event.current.type == EventType.Repaint) topBox = high;
        }

        void Waiting(float left, float right, float s)
        {
            float w = 320 * s, h = 54 * s;
            var r = new Rect((left + right - w) / 2, Screen.height * 0.45f, w, h);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(new Rect(r.x, r.y + 8 * s, w, 22 * s), $"{stage}…", centred);
            LabSkin.DrawRounded(new Rect(r.x + 20 * s, r.y + 36 * s, w - 40 * s, 8 * s), 4 * s, new Color(1, 1, 1, 0.12f));
            LabSkin.DrawRounded(new Rect(r.x + 20 * s, r.y + 36 * s, Mathf.Max(8 * s, (w - 40 * s) * progress), 8 * s), 4 * s, LabSkin.Accent);
        }

        void Timeline(float left, float right, float s)
        {
            var area = new Rect(left, Screen.height - 106 * s, right - left, 98 * s);
            GUI.Box(area, GUIContent.none, box);
            if (UnityEngine.Event.current.type == EventType.Repaint) boxes.Add(area);
            float x = area.x + 12 * s, y = area.y + 10 * s, h = 32 * s;
            if (GUI.Button(new Rect(x, y, 84 * s, h), (story != null ? storyRuns : playing) ? "Pause" : "Play", button)) Play();
            x += 96 * s;
            GUI.Label(new Rect(x, y + 3 * s, 114 * s, h), $"Year {Mathf.FloorToInt(year)}", title);
            x += 116 * s;
            float wide = area.xMax - 16 * s - x;
            float now = GUI.HorizontalSlider(new Rect(x, y + 8 * s, wide, h), year, 1, Last);
            if (Mathf.Abs(now - year) > 0.01f) { playing = false; goal = -1f; if (story != null) CloseStory(); year = Mathf.Round(now); }
            y += 44 * s; x = area.x + 12 * s;
            if (GUI.Button(new Rect(x, y, 34 * s, h), "−", button)) speed = Mathf.Max(1f, speed / 2f);
            GUI.Label(new Rect(x + 36 * s, y, 170 * s, h), speed == 1f ? "1 year a second" : $"{speed:0} years a second", centred);
            if (GUI.Button(new Rect(x + 208 * s, y, 34 * s, h), "+", button)) speed = Mathf.Min(64f, speed * 2f);
            float w = Mathf.Min(220 * s, area.xMax - x - 262 * s);
            if (GUI.Button(new Rect(area.xMax - 12 * s - w, y, w, h), story == null ? "Tell me a story (T)" : "Another story (T)", button)) Tell(story == null ? storyIndex : storyIndex + 1);
        }

        float StoryBox(float x, float width, float s)
        {
            var e = world.History.Events[story.Steps[storyAt]];
            var text = world.Writer.Sentence(e);
            if (storyAt > 0)
            {
                int gap = e.Year - world.History.Events[story.Steps[storyAt - 1]].Year;
                string lead = gap == 0 ? "In the same year. " : gap == 1 ? "A year later. " : $"{gap} years later. ";
                text.Insert(0, new Span(lead));
            }
            float pad = 12 * s, inner = width - pad * 2, high = Flow(text, 0, 0, inner, false);
            var r = new Rect(x, 8 * s, width, high + 96 * s);
            GUI.Box(r, GUIContent.none, box);
            if (UnityEngine.Event.current.type == EventType.Repaint) boxes.Add(r);
            GUI.Label(new Rect(r.x + pad, r.y + 8 * s, inner, 26 * s), story.Title, title);
            GUI.Label(new Rect(r.x + pad, r.y + 34 * s, inner, 26 * s), $"Story {storyIndex + 1} of {world.Stories.Count}  ·  step {storyAt + 1} of {story.Steps.Count}  ·  year {e.Year}", small);
            Flow(text, r.x + pad, r.y + 62 * s, inner, true);
            float y = r.yMax - 30 * s, w = 76 * s;
            if (GUI.Button(new Rect(r.x + pad, y, w, 24 * s), "Back", button)) { storyRuns = false; Go(storyAt - 1); }
            if (GUI.Button(new Rect(r.x + pad + w + 6 * s, y, w, 24 * s), "Next", button)) { storyRuns = false; Go(storyAt + 1); }
            if (GUI.Button(new Rect(r.xMax - pad - w, y, w, 24 * s), "Close", button)) CloseStory();
            return r.yMax;
        }

        float WhyBox(float x, float width, float s)
        {
            float pad = 12 * s, inner = width - pad * 2 - 24 * s;
            var lines = new List<List<Span>>();
            float high = 0f;
            foreach (int id in why)
            {
                var line = Dated(world.History.Events[id], false);
                lines.Add(line);
                high += Flow(line, 0, 0, inner, false) + 3 * s;
            }
            var r = new Rect(x, 8 * s, width, high + 42 * s);
            GUI.Box(r, GUIContent.none, box);
            if (UnityEngine.Event.current.type == EventType.Repaint) boxes.Add(r);
            GUI.Label(new Rect(r.x + pad, r.y + 7 * s, inner, 26 * s), why.Count > 1 ? $"Why? The {why.Count} links that led there" : "Nothing led to it: it began there", title);
            if (GUI.Button(new Rect(r.xMax - pad - 64 * s, r.y + 7 * s, 64 * s, 24 * s), "Close", button)) { CloseStory(); return 0f; }
            float y = r.y + 36 * s;
            for (int i = 0; i < lines.Count; i++)
            {
                GUI.Label(new Rect(r.x + pad, y, 24 * s, 26 * s), (i + 1).ToString(), small);
                y += Flow(lines[i], r.x + pad + 24 * s, y, inner, true) + 3 * s;
            }
            return r.yMax;
        }

        // ───────────────────────────── The panel ─────────────────────────────

        void WorldTab()
        {
            var h = world.History;
            var f = h.Frames[Mathf.Clamp(shown, 0, Last)];
            PanelGUI.Header("View (1-5)");
            var view = (MapView)GUILayout.SelectionGrid((int)state.View, Views, 3);
            if (view != state.View) { state.View = view; dirty = true; }
            PanelGUI.Header("That year");
            PanelGUI.Value("People", Writer.Grouped(f.Total));
            PanelGUI.Value("Towns · realms", $"{f.Towns} · {f.Realms}");
            Chart("people", people, "0");
            Chart("realms", realms, "0");
            PanelGUI.Header("Another world");
            settings.Seed = PanelGUI.IntSlider("Seed", settings.Seed, 1, 200);
            PanelGUI.Value("Years", settings.Years.ToString());
            settings.Years = Mathf.RoundToInt(GUILayout.HorizontalSlider(settings.Years / 50, 2, 12)) * 50;
            settings.Disasters = Mathf.Round(PanelGUI.Slider("Chance of disasters", settings.Disasters, 0f, 3f, "×0.0") * 10f) / 10f;
            settings.Warlike = Mathf.Round(PanelGUI.Slider("How warlike", settings.Warlike, 0f, 3f, "×0.0") * 10f) / 10f;
            settings.Peoples = PanelGUI.IntSlider("Peoples", settings.Peoples, 2, 6);
            if (PanelGUI.Button(settings.Equals(asked) ? "New world (R)" : "Make this world"))
            {
                if (settings.Equals(asked)) settings.Seed = settings.Seed % 200 + 1;
                Ask();
            }
            PanelGUI.Header("Measured");
            PanelGUI.Value("Events recorded", Writer.Grouped(h.Events.Count));
            PanelGUI.Value("Made in", $"{world.Milliseconds / 1000f:0.0} s");
            PanelGUI.Value("Year redrawn in", $"{redraw:0.0} ms");
            PanelGUI.Value("Frames a second", $"{fps:0}");
        }

        void Chart(string caption, ChartSeries series, string format)
        {
            var r = PanelGUI.Reserve(58);
            one[0] = series;
            float top = 0f;
            foreach (var p in series.Points) top = Mathf.Max(top, p.y);
            // Room above the line for the two labels
            LineChart.Draw(r, one, 0f, top * 1.45f, format, caption);
            float pad = 4 * PanelGUI.Scale;
            LabSkin.DrawRounded(new Rect(r.x + pad + (r.width - pad * 2) * Mathf.InverseLerp(1, Last, year), r.y + pad, 2f, r.height - pad * 2), 1, new Color(1, 1, 1, 0.55f));
        }

        void ChronicleTab(float inner)
        {
            everything = PanelGUI.Toggle("Small news too", everything);
            int y = Mathf.Clamp(shown, 0, Last);
            if (log == null || (logYear != y || logAll != everything) && UnityEngine.Event.current.type == EventType.Layout)
            {
                log = new List<List<Span>>(); logYear = y; logAll = everything;
                for (int i = world.History.Frames[y].Events - 1; i >= 0 && log.Count < 24; i--)
                {
                    var e = world.History.Events[i];
                    if (everything || Teller.Weight(e) >= 2f) log.Add(Dated(e));
                }
            }
            PanelGUI.Header($"Up to year {logYear}, newest first");
            foreach (var line in log) { Sentence(line, inner); PanelGUI.Space(5); }
        }

        Texture2D Shield(int seed)
        {
            if (!shields.TryGetValue(seed, out var t)) shields[seed] = t = new Arms(seed).Texture();
            return t;
        }

        void Words(string text, float width) => Sentence(new List<Span> { new Span(text) }, width);
        void Words(float width, params Span[] spans) => Sentence(new List<Span>(spans), width);
        Span Who(int id) => new Span(world.Writer.Short(world.History.Persons[id]), Page.Person, id);

        void Events(System.Predicate<Event> about, float inner, int most = 30)
        {
            // What has happened by the year on the map and after it: a page is a whole life
            var list = new List<Event>();
            foreach (var e in world.History.Events) if (about(e)) list.Add(e);
            // When there is too much, what matters most stays, in order
            if (list.Count > most)
            {
                list.Sort((a, b) => Teller.Weight(a) != Teller.Weight(b) ? Teller.Weight(b).CompareTo(Teller.Weight(a)) : a.Id - b.Id);
                list.RemoveRange(most, list.Count - most);
                list.Sort((a, b) => a.Id - b.Id);
            }
            foreach (var e in list) { Sentence(Dated(e), inner); PanelGUI.Space(4); }
        }

        void Heading(string name, int arms = -1)
        {
            GUILayout.BeginHorizontal();
            if (arms >= 0)
            {
                var r = GUILayoutUtility.GetRect(36 * PanelGUI.Scale, 43 * PanelGUI.Scale, GUILayout.Width(36 * PanelGUI.Scale));
                GUI.DrawTexture(r, Shield(arms));
                GUILayout.Space(8 * PanelGUI.Scale);
            }
            GUILayout.Label(name, title);
            GUILayout.EndHorizontal();
        }

        static string Capital(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        void PageTab(float inner)
        {
            var h = world.History; var w = world.Writer;
            int id = held.id, now = Mathf.Clamp(shown, 0, Last);
            PanelGUI.Space(6);
            switch (held.page)
            {
                case Page.Person:
                {
                    var p = h.Persons[id];
                    Heading(w.Full(p, p.Reigns.Count > 0 ? p.Reigns[p.Reigns.Count - 1].from : p.Born), p.House >= 0 ? h.Houses[p.House].ArmsSeed : -1);
                    Words((p.Born < 1 ? "Born before the chronicle begins" : $"Born in year {p.Born}") + (p.Alive ? $" and alive in year {Last}." : $", died in year {p.Died}, {Died(p.Fate)}."), inner);
                    Words($"{Sentenced(p.Traits)}.", inner);
                    foreach (var (realm, from, to) in p.Reigns) Words(inner, new Span("Ruled "), new Span(h.NameOf(h.Realms[realm], from), Page.Realm, realm), new Span(to < 0 ? $" from year {from}." : $" from year {from} to year {to}."));
                    if (p.Father >= 0) Words(inner, new Span("Child of "), Who(p.Father), new Span(" and "), Who(p.Mother), new Span("."));
                    if (p.Spouse >= 0) Words(inner, new Span("Wed to "), Who(p.Spouse), new Span("."));
                    if (p.Children.Count > 0)
                    {
                        var list = new List<Span> { new Span("Children: ") };
                        for (int i = 0; i < p.Children.Count; i++) { if (i > 0) list.Add(new Span(i == p.Children.Count - 1 ? " and " : ", ")); list.Add(Who(p.Children[i])); }
                        list.Add(new Span("."));
                        Sentence(list, inner);
                    }
                    if (PanelGUI.Button("Family tree")) { CloseStory(); tree = id; }
                    PanelGUI.Header("Life");
                    Events(e => e.A == id || e.B == id || e.Late == id || e.C == id && e.Kind == Kind.Birth, inner);
                    break;
                }
                case Page.Town:
                {
                    var t = h.Towns[id];
                    int y = Mathf.Max(t.Founded, t.Abandoned >= 0 ? Mathf.Min(now, t.Abandoned) : now);
                    var f = h.Frames[now];
                    Heading(h.NameOf(t, y));
                    Words($"Founded in year {t.Founded}. Its name is in the tongue of the {h.Folk[h.PeopleOf(t, y)]}." + (t.Abandoned >= 0 ? $" A ruin since year {t.Abandoned}." : ""), inner);
                    var said = new List<string>();
                    foreach (var n in t.Names)
                        for (int k = n.year; k <= y; k += 5) { string name = h.Tongues[n.tongue].Say(n.root, k); if (said.Count == 0 || said[said.Count - 1] != name) said.Add(name); }
                    if (said.Count > 1) Words("Its name has been said: " + string.Join(", then ", said) + ".", inner);
                    if (id < f.Pop.Length && f.Pop[id] > 0)
                    {
                        Words($"In year {now}: {Writer.Count(f.Pop[id], "soul", "souls")}.", inner);
                        int owner = f.Owner[t.District];
                        if (owner >= 0) Words(inner, new Span("Held by "), new Span(h.NameOf(h.Realms[owner], now), Page.Realm, owner), new Span("."));
                        else Words("Nobody rules over it.", inner);
                        Words(inner, new Span("They follow "), new Span(w.Name(h.Faiths[f.Faith[id]]), Page.Faith, f.Faith[id]), new Span("."));
                    }
                    var d = h.Land.Districts[t.District];
                    var has = new List<string>();
                    if (d.River) has.Add("a river");
                    if (d.Coast) has.Add("a harbour");
                    if (d.High) has.Add("hill country");
                    if (d.Timber) has.Add("timber");
                    if (d.Ore != Ore.None) has.Add(d.Ore.ToString().ToLowerInvariant());
                    if (has.Count > 0) Words("It has " + string.Join(", ", has) + ".", inner);
                    PanelGUI.Header("Its years");
                    Events(e => e.Town == id || e.Town2 == id, inner);
                    break;
                }
                case Page.Realm:
                {
                    var r = h.Realms[id];
                    int y = Mathf.Max(r.Founded, now);
                    Heading("The realm of " + h.NameOf(r, y), h.Houses[world.Art.HouseIn(r, y)].ArmsSeed);
                    Words($"Founded in year {r.Founded}" + (r.Fell >= 0 ? $" and ended in year {r.Fell}." : $" and still standing in year {Last}."), inner);
                    Words(inner, new Span("Its seat: "), new Span(h.NameOf(h.Towns[r.Capital], y), Page.Town, r.Capital), new Span("."));
                    PanelGUI.Header("Who wore the crown");
                    // Somebody who came back is listed once for each reign, all in order of years
                    var reigns = new List<(int from, int who)>();
                    foreach (int ruler in r.Rulers)
                        foreach (var (realm, from, _) in h.Persons[ruler].Reigns)
                            if (realm == id && !reigns.Contains((from, ruler))) reigns.Add((from, ruler));
                    reigns.Sort();
                    foreach (var (from, ruler) in reigns) Words(inner, new Span(from.ToString(), Page.Year, from), new Span("  "), Who(ruler), new Span(" of the house of " + h.NameOf(h.Houses[h.Persons[ruler].House])));
                    PanelGUI.Header("Its years");
                    Events(e => e.Realm == id || e.Realm2 == id, inner);
                    break;
                }
                case Page.Thing:
                {
                    var t = h.Things[id];
                    Heading(Capital(w.Name(t)));
                    Words($"Made in year {t.Made}.", inner);
                    PanelGUI.Header("Who has had it");
                    foreach (var (from, holder, who, _) in t.Owners)
                    {
                        var date = new Span(from.ToString(), Page.Year, from);
                        if (holder == Holder.Person) Words(inner, date, new Span("  "), Who(who));
                        else if (holder == Holder.Town) Words(inner, date, new Span("  the people of "), new Span(h.NameOf(h.Towns[who], from), Page.Town, who));
                        else Words(inner, date, new Span("  nobody: it was lost"));
                    }
                    PanelGUI.Header("Its story");
                    Events(e => e.Thing == id, inner);
                    break;
                }
                case Page.Faith:
                {
                    var faith = h.Faiths[id];
                    Heading(Capital(w.Name(faith)));
                    if (faith.Prophet >= 0) Words(inner, new Span($"First taught in year {faith.Born} by "), Who(faith.Prophet), new Span("."));
                    else Words("As old as its people.", inner);
                    PanelGUI.Header("Its years");
                    Events(e => e.Faith == id, inner);
                    break;
                }
                default:
                    PanelGUI.Muted("Click a town or a realm on the map, or any name in a sentence.");
                    break;
            }
        }

        static string Died(Fate fate) => fate switch { Fate.Battle => "in battle", Fate.Plague => "of the plague", Fate.Age => "of old age", _ => "of a sickness" };

        public static string Sentenced(Trait traits)
        {
            var words = new List<string>();
            foreach (Trait t in System.Enum.GetValues(typeof(Trait)))
                if ((traits & t) != 0) words.Add(t.ToString().ToLowerInvariant());
            string all = string.Join(" and ", words);
            return Capital(all);
        }

        // ───────────────────────────── A family ─────────────────────────────

        void Tree(Rect r, float s)
        {
            var h = world.History; var w = world.Writer;
            var ink = new Color32(80, 56, 38, 255);
            LabSkin.DrawRounded(r, 10 * s, new Color32(232, 216, 176, 255));
            if (UnityEngine.Event.current.type == EventType.Repaint) { boxes.Add(r); topBox = 0f; }
            var p = h.Persons[tree];
            GUI.Label(new Rect(r.x + 14 * s, r.y + 10 * s, r.width - 100 * s, 24 * s), "The family of " + w.Short(p) + (p.House >= 0 ? ", house of " + h.NameOf(h.Houses[p.House]) : ""), paperName);
            if (GUI.Button(new Rect(r.xMax - 82 * s, r.y + 8 * s, 70 * s, 26 * s), "Close", button)) { tree = -1; return; }
            var inside = new Rect(r.x + 6 * s, r.y + 42 * s, r.width - 12 * s, r.height - 48 * s);
            if (family == null || !familyOf.Equals((tree, inside.width, inside.height))) { family = new Family(h, tree, inside.width, inside.height); familyOf = (tree, inside.width, inside.height); }
            // Lines first: down from the parent, along, and down to each child
            foreach (var b in family.Boxes)
            {
                if (b.Parent < 0) continue;
                var from = family.Boxes[b.Parent].At;
                float x0 = inside.x + from.center.x, y0 = inside.y + from.yMax, x1 = inside.x + b.At.center.x, y1 = inside.y + b.At.y, mid = y1 - 7 * s;
                LabSkin.DrawRounded(new Rect(x0 - 1, y0, 2, mid - y0), 1, ink);
                LabSkin.DrawRounded(new Rect(Mathf.Min(x0, x1) - 1, mid - 1, Mathf.Abs(x1 - x0) + 2, 2), 1, ink);
                LabSkin.DrawRounded(new Rect(x1 - 1, mid, 2, y1 - mid), 1, ink);
            }
            int chosen = -1;
            foreach (var b in family.Boxes)
            {
                var at = new Rect(inside.x + b.At.x, inside.y + b.At.y, b.At.width, b.At.height);
                LabSkin.DrawRounded(at, 5 * s, b.Person == tree ? new Color32(255, 248, 214, 255) : new Color32(244, 232, 198, 255));
                if (b.Person < 0) { GUI.Label(new Rect(at.x + 8 * s, at.center.y - 9 * s, at.width, 20 * s), $"and {b.More} more", paperSmall); continue; }
                var q = h.Persons[b.Person];
                float x = at.x + 4 * s;
                if (q.House >= 0) { GUI.DrawTexture(new Rect(x, at.y + 5 * s, 20 * s, 24 * s), Shield(h.Houses[q.House].ArmsSeed)); x += 23 * s; }
                float room = at.xMax - x - 2;
                GUI.Label(new Rect(x, at.y + 5 * s, room, 20 * s), w.Short(q), paperName);
                string born = q.Born < 1 ? "old" : q.Born.ToString();
                GUI.Label(new Rect(x, at.y + 22 * s, room, 18 * s), q.Alive ? $"born {born}" : q.Born < 1 ? $"died {q.Died}" : $"{born} to {q.Died}", paperSmall);
                string note = q.Reigns.Count > 0 ? (q.Female ? "queen of " : "king of ") + h.NameOf(h.Realms[q.Reigns[0].realm], q.Reigns[0].from) : q.Spouse >= 0 ? "wed " + w.Short(h.Persons[q.Spouse]) : "";
                if (at.height > 54 * s) GUI.Label(new Rect(at.x + 4 * s, at.y + 40 * s, at.width - 6 * s, 18 * s), note, paperSmall);
                if (GUI.Button(at, GUIContent.none, GUIStyle.none)) chosen = b.Person;
            }
            if (chosen >= 0) Open(Page.Person, chosen);
        }
    }
}
