// Miguel Rodríguez Gallego
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary>
    ///     Some centuries lived one year at a time. Nothing is decided in advance: towns grow as far as their ground feeds
    ///     them, and what happens is written down with what brought it about. Same seed, same history
    /// </summary>
    public sealed partial class History
    {
        public readonly HistorySettings Settings;
        public readonly Land Land;
        public readonly List<Event> Events = new List<Event>();
        public readonly List<Town> Towns = new List<Town>();
        public readonly List<Realm> Realms = new List<Realm>();
        public readonly List<Person> Persons = new List<Person>();
        public readonly List<House> Houses = new List<House>();
        public readonly List<Faith> Faiths = new List<Faith>();
        public readonly List<Thing> Things = new List<Thing>();
        public readonly List<Road> Roads = new List<Road>();
        public readonly List<Tongue> Tongues = new List<Tongue>();
        /// <summary> What each people calls itself </summary>
        public readonly List<string> Folk = new List<string>();
        /// <summary> One for the empty land (year 0) and one for the end of each year lived </summary>
        public readonly List<Frame> Frames = new List<Frame>();
        /// <summary> The town of each district, if any, and the realm that holds it </summary>
        public int[] TownIn, Owner;
        public int Year { get; private set; }
        readonly System.Random random;
        readonly HashSet<string> used = new HashSet<string>();
        int births, deaths;

        public History(Land land, HistorySettings settings)
        {
            Land = land; Settings = settings;
            random = new System.Random(settings.Seed * 31 + 17);
            TownIn = new int[land.Districts.Count]; Owner = new int[land.Districts.Count];
            for (int i = 0; i < TownIn.Length; i++) TownIn[i] = Owner[i] = -1;
            Begin();
            NameStreams();
        }

        /// <summary> The long rivers, named, and the one that runs by the town of each district (or -1) </summary>
        public readonly List<Stream> Streams = new List<Stream>();
        int[] streamBy;

        void NameStreams()
        {
            // A dice of its own: the history does not change with the number of rivers
            var dice = new System.Random(Settings.Seed * 61 + 5);
            var web = Land.Web;
            foreach (var river in Land.World.Rivers)
            {
                if (Streams.Count >= 9) break;
                if (river.Length <= 14f) continue;
                Vector2 middle = web.At[river.Nodes[river.Nodes.Count / 2]];
                int people = 0; float near = float.MaxValue;
                for (int k = 0; k < Tongues.Count; k++)
                {
                    float d = Vector2.Distance(middle, web.At[Towns[k].Node]);
                    if (d < near) { near = d; people = k; }
                }
                Streams.Add(new Stream { People = people, Root = Tongues[people].Root(dice, 1), Nodes = river.Nodes, Length = river.Length });
            }
            streamBy = new int[Land.Districts.Count];
            for (int i = 0; i < streamBy.Length; i++)
            {
                streamBy[i] = -1;
                float near = 3.5f;
                for (int s = 0; s < Streams.Count; s++)
                    foreach (int n in Streams[s].Nodes)
                    {
                        float d = Vector2.Distance(web.At[n], web.At[Land.Districts[i].Seat]);
                        if (d < near) { near = d; streamBy[i] = s; }
                    }
            }
        }

        public string NameOf(Stream stream, int year) => Tongues[stream.People].Say(stream.Root, year);

        /// <summary> The named river by a town, or null </summary>
        public Stream StreamBy(int town) => streamBy[Towns[town].District] < 0 ? null : Streams[streamBy[Towns[town].District]];

        public static History Of(HistorySettings settings)
        {
            var history = new History(new Land(settings.Seed), settings);
            var run = history.Run();
            while (run.MoveNext()) { }
            return history;
        }

        /// <summary> Lives the years that are left, stopping after each one </summary>
        public IEnumerator Run(int until = -1)
        {
            if (until < 0) until = Settings.Years;
            while (Year < until) { Step(); yield return null; }
        }

        bool Chance(double p) => random.NextDouble() < p;
        int Round(float x) => (int)x + (Chance(x - (int)x) ? 1 : 0);
        T Any<T>(IReadOnlyList<T> list) => list[random.Next(list.Count)];

        Event Add(Kind kind, params int[] causes)
        {
            var e = new Event { Id = Events.Count, Year = Year, Kind = kind };
            foreach (int c in causes) if (c >= 0 && !e.Causes.Contains(c)) e.Causes.Add(c);
            Events.Add(e);
            return e;
        }

        void Give(Event e, int district, int realm)
        {
            (e.Transfers ??= new List<(int, int)>()).Add((district, realm));
            Owner[district] = realm;
        }

        void Begin()
        {
            Year = 1;
            var seats = new List<District>();
            var fit = new List<District>(Land.Districts);
            fit.Sort((a, b) => b.Room != a.Room ? b.Room.CompareTo(a.Room) : a.Id.CompareTo(b.Id));
            int family = random.Next(6);
            for (float apart = 36f; seats.Count < Settings.Peoples && apart > 2f; apart -= 4f)
                foreach (var d in fit)
                {
                    if (seats.Count >= Settings.Peoples) break;
                    bool free = !seats.Contains(d);
                    foreach (var s in seats) if (Vector2.Distance(Land.Web.At[s.Seat], Land.Web.At[d.Seat]) < apart) free = false;
                    if (free) seats.Add(d);
                }
            foreach (var seat in seats)
            {
                int k = Tongues.Count;
                Tongues.Add(new Tongue(random, family + k, Settings.Years, used));
                Folk.Add(Tongues[k].Say(Tongues[k].Root(random, 4), 0));
                Faiths.Add(new Faith { Id = k, Born = 0, People = k, Root = Tongues[k].Root(random, 5), Form = k % 4 });
                var town = Build(seat, k, 500 + random.Next(300), k);
                births += town.Pop;
                var e = Add(Kind.Settled);
                e.Town = town.Id; e.District = seat.Id; e.N = town.Pop; e.M = k;
                town.Born = e.Id;
            }
            // Year 0 is the land before anybody: year 1, the first roofs
            Frames.Add(new Frame { Owner = new short[Owner.Length], Pop = new int[0], Faith = new byte[0] });
            for (int i = 0; i < Owner.Length; i++) Frames[0].Owner[i] = -1;
            Keep();
        }

        Town Build(District d, int people, int pop, int faith)
        {
            var town = new Town { Id = Towns.Count, District = d.Id, Node = d.Seat, Pop = pop, Founded = Year, Faith = faith, Port = d.Coast, River = d.River };
            town.Names.Add((Year, people, Tongues[people].Root(random, 0)));
            Towns.Add(town);
            TownIn[d.Id] = town.Id;
            return town;
        }

        public int PeopleOf(Town town, int year = int.MaxValue)
        {
            int k = town.Names[0].tongue;
            foreach (var n in town.Names) if (n.year <= year) k = n.tongue;
            return k;
        }

        public string NameOf(Town town, int year)
        {
            var name = town.Names[0];
            foreach (var n in town.Names) if (n.year <= year) name = n;
            return Tongues[name.tongue].Say(name.root, year);
        }

        public string NameOf(Realm realm, int year) => Tongues[realm.People].Say(realm.Root, Math.Max(year, realm.Founded));
        public string NameOf(Person person) => Tongues[person.People].Say(person.Root, person.Born);
        public string NameOf(House house) => Tongues[house.People].Say(house.Root, 0);

        void Step()
        {
            Year++;
            births = deaths = 0;
            Harm();
            Grow();
            Settle();
            Crown();
            Lives();
            Wars();
            Unrest();
            Trade();
            Beliefs();
            Treasures();
            Keep();
        }

        void Keep()
        {
            var f = new Frame { Owner = new short[Owner.Length], Pop = new int[Towns.Count], Faith = new byte[Towns.Count], Births = births, Deaths = deaths, Events = Events.Count };
            for (int i = 0; i < Owner.Length; i++) f.Owner[i] = (short)Owner[i];
            for (int i = 0; i < Towns.Count; i++)
            {
                f.Pop[i] = Towns[i].Alive ? Towns[i].Pop : 0;
                f.Faith[i] = (byte)Towns[i].Faith;
                f.Total += f.Pop[i];
                if (Towns[i].Alive) f.Towns++;
            }
            foreach (var r in Realms) if (r.Alive) f.Realms++;
            if (Frames.Count > Year) Frames[Year] = f; else Frames.Add(f);
        }

        /// <summary> People of a town die: the only way out of the count </summary>
        int Kill(Town town, float share)
        {
            int lost = Math.Min(town.Pop, Round(town.Pop * share));
            town.Pop -= lost; deaths += lost;
            return lost;
        }

        float Room(Town town)
        {
            var d = Land.Districts[town.District];
            float room = d.Room * (1f + Year / 450f);
            foreach (var r in Roads) if (r.A == town.Id || r.B == town.Id) room *= 1.08f;
            if (d.Ore != Ore.None) room *= 1.2f;
            return room;
        }

        void Grow()
        {
            var room = new float[Towns.Count];
            foreach (var t in Towns) room[t.Id] = Land.Districts[t.District].Room * (1f + Year / 450f) * (Land.Districts[t.District].Ore != Ore.None ? 1.2f : 1f);
            foreach (var r in Roads) { room[r.A] *= 1.08f; room[r.B] *= 1.08f; }
            foreach (var t in Towns)
            {
                if (!t.Alive) continue;
                float full = t.Pop / room[t.Id];
                int born = Round(t.Pop * (0.034f + 0.012f * (float)random.NextDouble()));
                t.Pop += born; births += born;
                Kill(t, 0.025f + 0.018f * full * full * full);
            }
        }

        /// <summary> Full towns send some of their own away; towns that are left with nobody become ruins </summary>
        void Settle()
        {
            int count = Towns.Count;
            var places = new List<District>();
            for (int i = 0; i < count; i++)
            {
                var t = Towns[i];
                if (!t.Alive) continue;
                if (t.Pop < 60) { Abandon(t); continue; }
                if (t.Pop < 450 || t.Pop < Room(t) * 0.28f || !Chance(0.09)) continue;
                var d = Land.Districts[t.District];
                int realm = Owner[d.Id];
                places.Clear();
                foreach (int n in d.Near) if (TownIn[n] < 0 && (Owner[n] < 0 || Owner[n] == realm)) places.Add(Land.Districts[n]);
                if (places.Count == 0 && d.Coast && Chance(0.3))
                    foreach (int n in d.OverSea) if (TownIn[n] < 0 && (Owner[n] < 0 || Owner[n] == realm)) places.Add(Land.Districts[n]);
                if (places.Count == 0) continue;
                places.Sort((a, b) => b.Room != a.Room ? b.Room.CompareTo(a.Room) : a.Id.CompareTo(b.Id));
                var to = places[random.Next(Math.Min(2, places.Count))];
                int settlers = t.Pop / 5;
                t.Pop -= settlers;
                var town = Build(to, PeopleOf(t), settlers, t.Faith);
                // The reason: what last hurt the old town, or else only that it had been founded and filled up
                bool hurt = t.Hurt >= 0 && Year - Events[t.Hurt].Year < 8;
                var e = Add(Kind.Founded, hurt ? t.Hurt : t.Born);
                e.Town = town.Id; e.Town2 = t.Id; e.District = to.Id; e.N = settlers; e.M = hurt ? 1 : 0; e.Realm = realm;
                if (Owner[to.Id] != realm) Give(e, to.Id, realm);
                town.Born = e.Id;
                if (town.Port && t.Port && !d.Near.Contains(to.Id)) Lay(t, town, true, e.Id);
            }
        }

        void Abandon(Town t)
        {
            var d = Land.Districts[t.District];
            var e = Add(Kind.Abandoned, t.Hurt >= 0 && Year - Events[t.Hurt].Year < 25 ? t.Hurt : t.Born);
            e.Town = t.Id; e.District = d.Id; e.N = t.Pop; e.Realm = Owner[d.Id];
            // Who is left walks to the nearest town, or is not heard of again
            Town refuge = null;
            foreach (int n in d.Near) if (TownIn[n] >= 0 && Towns[TownIn[n]].Alive) { refuge = Towns[TownIn[n]]; break; }
            if (refuge != null) { refuge.Pop += t.Pop; e.Town2 = refuge.Id; } else deaths += t.Pop;
            t.Pop = 0; t.Abandoned = Year; TownIn[d.Id] = -1;
            foreach (var thing in Things) if (thing.Now.holder == Holder.Town && thing.Now.id == t.Id) Lose(thing, d.Id, e.Id);
            var realm = e.Realm >= 0 ? Realms[e.Realm] : null;
            if (realm == null || !realm.Alive || realm.Capital != t.Id) return;
            int next = Biggest(realm.Id);
            if (next >= 0) realm.Capital = next;
            else Fall(realm, null, e.Id);
        }

        int Biggest(int realm, int but = -1)
        {
            int best = -1;
            foreach (var t in Towns) if (t.Alive && t.Id != but && Owner[t.District] == realm && (best < 0 || t.Pop > Towns[best].Pop)) best = t.Id;
            return best;
        }
    }
}
