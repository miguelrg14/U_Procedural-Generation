// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary> What is not decided by any crown: harvests, sickness, the earth, trade, faith and lost things </summary>
    public sealed partial class History
    {
        readonly Dictionary<int, float> trade = new Dictionary<int, float>();
        /// <summary> The last disaster that could make somebody see a god in it </summary>
        int shock = -1;

        List<Town> Living(Predicate<Town> which)
        {
            var list = new List<Town>();
            foreach (var t in Towns) if (t.Alive && which(t)) list.Add(t);
            return list;
        }

        Event Blow(Kind kind, Town town, float share, params int[] causes)
        {
            var e = Add(kind, causes);
            e.Town = town.Id; e.District = town.District; e.Realm = Owner[town.District];
            e.N = Kill(town, share);
            town.Hurt = e.Id;
            return e;
        }

        void Harm()
        {
            float much = Settings.Disasters;
            var all = Living(t => true);
            if (all.Count == 0) return;
            if (Year > 20 && Chance(0.011 * much)) Plague();
            if (Chance(Math.Min(0.05, 0.004 * all.Count) * much))
            {
                var wet = Living(t => t.River);
                if (wet.Count > 0)
                {
                    var t = Any(wet);
                    var e = Blow(Kind.Flood, t, 0.05f + 0.07f * (float)random.NextDouble());
                    if (t.Bridge >= 0) { t.Bridge = -1; e.M = 1; }
                    foreach (var thing in Things)
                        if (thing.Now.holder == Holder.Town && thing.Now.id == t.Id && Chance(0.5)) Lose(thing, t.District, e.Id);
                }
            }
            if (Chance(Math.Min(0.03, 0.003 * all.Count) * much))
            {
                var t = Any(all);
                var e = Blow(Kind.Famine, t, 0.08f + 0.1f * (float)random.NextDouble());
                foreach (int n in Land.Districts[t.District].Near)
                    if (TownIn[n] >= 0) { e.N += Kill(Towns[TownIn[n]], 0.07f); Towns[TownIn[n]].Hurt = e.Id; }
                shock = e.Id;
            }
            if (Chance(0.025 * much))
            {
                var big = Living(t => t.Pop > 1500);
                if (big.Count > 0) Blow(Kind.Fire, Any(big), 0.05f);
            }
            if (Chance(0.005 * much))
            {
                var fire = Land.Districts.FindAll(d => d.Volcano);
                if (fire.Count == 0) return;
                var d = Any(fire);
                var near = new List<Town>();
                if (TownIn[d.Id] >= 0) near.Add(Towns[TownIn[d.Id]]);
                foreach (int n in d.Near) if (TownIn[n] >= 0) near.Add(Towns[TownIn[n]]);
                if (near.Count == 0) return;
                var e = Blow(Kind.Eruption, near[0], near[0].District == d.Id ? 0.75f : 0.35f);
                e.District = d.Id;
                for (int i = 1; i < near.Count; i++) { e.N += Kill(near[i], 0.1f); near[i].Hurt = e.Id; }
                shock = e.Id;
                if (near[0].Pop < 500)
                {
                    foreach (var thing in Things)
                        if (thing.Now.holder == Holder.Town && thing.Now.id == near[0].Id) Lose(thing, near[0].District, e.Id);
                    Abandon(near[0]);
                }
            }
        }

        /// <summary> It comes in by the busiest road and travels on by the others </summary>
        void Plague()
        {
            var ports = Living(t => t.Pop > 1200 && (t.Port || Roads.Exists(r => r.A == t.Id || r.B == t.Id)));
            if (ports.Count == 0) return;
            var first = Any(ports);
            var road = Roads.Find(r => r.A == first.Id || r.B == first.Id);
            var e = Add(Kind.Plague, road != null ? RoadEvent(road) : first.Born);
            e.Town = first.Id; e.District = first.District; e.Realm = Owner[first.District];
            var reached = new List<Town> { first };
            for (int i = 0; i < reached.Count; i++)
                foreach (var r in Roads)
                {
                    int next = r.A == reached[i].Id ? r.B : r.B == reached[i].Id ? r.A : -1;
                    if (next >= 0 && Towns[next].Alive && !reached.Contains(Towns[next]) && Chance(0.55)) reached.Add(Towns[next]);
                }
            foreach (var t in reached) { e.N += Kill(t, 0.1f + 0.2f * (float)random.NextDouble()); t.Hurt = e.Id; }
            e.M = reached.Count;
            shock = e.Id;
            foreach (var r in Realms)
                if (r.Alive && reached.Contains(Towns[r.Capital]) && Chance(0.18)) Die(Persons[r.Ruler], Fate.Plague, e.Id);
        }

        int RoadEvent(Road road)
        {
            foreach (var e in Events) if (e.Kind == Kind.Road && e.M == road.Id) return e.Id;
            return Towns[road.B].Born;
        }

        Road Lay(Town a, Town b, bool sea, int cause)
        {
            var way = Land.Way(a.Node, b.Node, sea);
            if (way == null) return null;
            var road = new Road { Id = Roads.Count, A = a.Id, B = b.Id, Built = Year, Nodes = way, Sea = sea };
            Roads.Add(road);
            var e = Add(Kind.Road, cause, a.Born);
            e.Town = a.Id; e.Town2 = b.Id; e.M = road.Id; e.District = b.District; e.Realm = Owner[a.District]; e.N = sea ? 1 : 0;
            return road;
        }

        void Trade()
        {
            int count = Towns.Count;
            for (int i = 0; i < count; i++)
            {
                var a = Towns[i];
                if (!a.Alive) continue;
                var da = Land.Districts[a.District];
                foreach (int n in da.Near)
                {
                    int j = TownIn[n];
                    if (j <= i || !Towns[j].Alive) continue;
                    var b = Towns[j]; var db = Land.Districts[n];
                    if (Owner[da.Id] >= 0 && Owner[n] >= 0 && AtWar(Owner[da.Id], Owner[n])) continue;
                    int key = i * 4096 + j;
                    trade.TryGetValue(key, out float sum);
                    if (sum < 0f) continue;
                    // Those who have different things to sell buy more from each other
                    float differ = da.Ore != db.Ore || da.Coast != db.Coast || da.Timber != db.Timber ? 1.6f : 1f;
                    sum += Mathf.Sqrt((float)a.Pop * b.Pop) / 1000f * differ;
                    if (sum > 45f && Chance(0.12)) { Lay(a, b, false, b.Born); sum = -1f; }
                    trade[key] = sum;
                }
                if (a.Pop < 1300 || !Chance(0.006)) continue;
                // Riches and fears turn into stone
                WorkOf what; int why;
                bool hurt = a.Hurt >= 0 && Year - Events[a.Hurt].Year < 25;
                var road = Roads.Find(r => !r.Sea && (r.A == a.Id || r.B == a.Id));
                var realm = Owner[a.District] >= 0 ? Realms[Owner[a.District]] : null;
                if (a.Walls < 0 && hurt && (Events[a.Hurt].Kind == Kind.Battle || Events[a.Hurt].Kind == Kind.Taken)) { what = WorkOf.Walls; why = a.Hurt; }
                else if (a.Bridge < 0 && a.River && road != null) { what = WorkOf.Bridge; why = hurt && Events[a.Hurt].Kind == Kind.Flood ? a.Hurt : RoadEvent(road); }
                else if (a.Tower < 0 && realm != null && realm.Capital == a.Id) { what = WorkOf.Tower; why = realm.Change; }
                else if (a.Temple < 0 && a.Pop > 2500) { what = WorkOf.Temple; why = Faiths[a.Faith].Event >= 0 ? Faiths[a.Faith].Event : a.Born; }
                else continue;
                var e = Add(Kind.Work, why);
                e.Town = a.Id; e.District = a.District; e.M = (int)what; e.Realm = realm?.Id ?? -1; e.A = realm?.Ruler ?? -1;
                if (what == WorkOf.Walls) a.Walls = e.Id; else if (what == WorkOf.Bridge) a.Bridge = e.Id; else if (what == WorkOf.Tower) a.Tower = e.Id; else a.Temple = e.Id;
                if (what == WorkOf.Temple && Chance(0.4)) Make(ThingKind.Horn, null, e.Id, a);
            }
        }

        void Beliefs()
        {
            if (shock >= 0 && Year - Events[shock].Year <= 2 && Faiths.Count < 9 && Events[shock].Town >= 0 && Towns[Events[shock].Town].Alive && Chance(0.1))
            {
                var town = Towns[Events[shock].Town];
                var prophet = Born(PeopleOf(town), Chance(0.45), Year - 20 - random.Next(30), -1);
                var faith = new Faith { Id = Faiths.Count, Born = Year, Prophet = prophet.Id, People = prophet.People, Root = Tongues[prophet.People].Root(random, 5), Form = random.Next(4) };
                Faiths.Add(faith);
                var e = Add(Kind.Faith, shock);
                e.A = prophet.Id; e.Town = town.Id; e.Faith = faith.Id; e.District = town.District; e.Realm = Owner[town.District];
                faith.Event = prophet.BornEvent = e.Id;
                town.Faith = faith.Id;
                Make(ThingKind.Relic, null, e.Id, town);
                shock = -1;
            }
            foreach (var road in Roads)
            {
                var a = Towns[road.A]; var b = Towns[road.B];
                if (!a.Alive || !b.Alive || a.Faith == b.Faith || !Chance(0.012)) continue;
                if (Faiths[a.Faith].Born > Faiths[b.Faith].Born) b.Faith = a.Faith; else a.Faith = b.Faith;
            }
            foreach (var r in Realms)
            {
                if (!r.Alive) continue;
                int faith = Towns[r.Capital].Faith;
                if (faith == r.Faith || Faiths[faith].Event < 0 || !Chance(0.06)) continue;
                var e = Add(Kind.Converted, Faiths[faith].Event, r.Change);
                e.A = r.Ruler; e.Realm = r.Id; e.Faith = faith; e.District = Towns[r.Capital].District;
                r.Faith = faith;
                foreach (var t in Towns) if (t.Alive && Owner[t.District] == r.Id && Chance(0.4)) t.Faith = faith;
            }
        }

        void Make(ThingKind kind, Person owner, int cause, Town keep = null)
        {
            if (Things.Count >= 60) return;
            int people = owner?.People ?? PeopleOf(keep);
            var thing = new Thing { Id = Things.Count, Kind = kind, People = people, Made = Year, Root = Tongues[people].Root(random, 5), Origin = owner != null && owner.Realm >= 0 ? owner.Realm : Owner[keep?.District ?? Towns[0].District] };
            Things.Add(thing);
            var e = Add(Kind.Made, cause);
            e.Thing = thing.Id; e.A = owner?.Id ?? -1; e.Town = keep?.Id ?? -1; e.Realm = thing.Origin;
            e.District = keep?.District ?? (thing.Origin >= 0 ? Towns[Realms[thing.Origin].Capital].District : -1);
            if (owner != null) Hand(thing, Holder.Person, owner.Id, e.Id); else Hand(thing, Holder.Town, keep.Id, e.Id);
        }

        void Hand(Thing thing, Holder holder, int id, int ev) => thing.Owners.Add((Year, holder, id, ev));

        void Lose(Thing thing, int district, int cause)
        {
            var e = Add(Kind.Lost, cause);
            e.Thing = thing.Id; e.District = district;
            Hand(thing, Holder.Lost, district, e.Id);
        }

        void Loot(Thing thing, int winner, int cause)
        {
            var e = Add(Kind.Looted, cause);
            e.Thing = thing.Id; e.A = winner; e.Realm = Persons[winner].Realm; e.District = Events[cause].District;
            Hand(thing, Holder.Person, winner, e.Id);
        }

        void Treasures()
        {
            foreach (var thing in Things)
            {
                var now = thing.Now;
                if (now.holder != Holder.Lost || Year - now.year < 4 || !Chance(0.014)) continue;
                var d = Land.Districts[now.id];
                int town = TownIn[d.Id];
                for (int k = 0; town < 0 && k < d.Near.Count; k++) town = TownIn[d.Near[k]];
                if (town < 0) continue;
                var t = Towns[town];
                int realm = Owner[t.District];
                var e = Add(Kind.Found, now.ev);
                e.Thing = thing.Id; e.Town = town; e.Realm = realm; e.District = d.Id; e.N = Year - now.year;
                if (realm >= 0) { e.A = Realms[realm].Ruler; Hand(thing, Holder.Person, e.A, e.Id); }
                else Hand(thing, Holder.Town, town, e.Id);
                if (realm >= 0 && thing.Origin >= 0 && thing.Origin != realm && Realms[thing.Origin].Alive) Resent(Realms[thing.Origin], realm, Motive.Relic, e.Id);
            }
        }
    }
}
