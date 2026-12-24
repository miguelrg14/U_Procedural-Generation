// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary> Wars, risings, falls and returns: each one with what started it and what it leaves behind </summary>
    public sealed partial class History
    {
        public sealed class War { public int Id, Attacker, Defender, Start, Length, Event, Last, Taken; }
        public readonly List<War> AllWars = new List<War>();
        readonly List<War> wars = new List<War>();

        bool AtWar(int a, int b) { foreach (var w in wars) if (w.Attacker == a && w.Defender == b || w.Attacker == b && w.Defender == a) return true; return false; }
        bool Fighting(int a) { foreach (var w in wars) if (w.Attacker == a || w.Defender == a) return true; return false; }

        float Strength(int realm)
        {
            float s = 0f;
            foreach (var t in Towns) if (t.Alive && Owner[t.District] == realm) s += t.Pop;
            return s;
        }

        /// <summary> Towns of one realm that the other can march or sail to </summary>
        List<Town> Reach(int from, int to)
        {
            var list = new List<Town>();
            foreach (var t in Towns)
            {
                if (!t.Alive || Owner[t.District] != to) continue;
                var d = Land.Districts[t.District];
                bool near = false;
                foreach (int n in d.Near) if (Owner[n] == from) { near = true; break; }
                if (!near) foreach (int n in d.OverSea) if (Owner[n] == from && TownIn[n] >= 0) { near = true; break; }
                // Or across one empty district between them
                if (!near)
                    foreach (int n in d.Near)
                    {
                        if (Owner[n] >= 0 || TownIn[n] >= 0) continue;
                        foreach (int m in Land.Districts[n].Near) if (Owner[m] == from && TownIn[m] >= 0) { near = true; break; }
                        if (near) break;
                    }
                if (near) list.Add(t);
            }
            return list;
        }

        void Wars()
        {
            int realms = Realms.Count;
            for (int a = 0; a < realms; a++)
            {
                var r = Realms[a];
                if (!r.Alive || r.Truce > Year || Fighting(a)) continue;
                var ruler = Persons[r.Ruler];
                if (Year - ruler.Born < 16) continue;
                for (int b = 0; b < realms; b++)
                {
                    var o = Realms[b];
                    if (b == a || !o.Alive || Fighting(b) || Reach(a, b).Count == 0) continue;
                    double p = 0; var motive = Motive.Ambition; int cause = -1;
                    var grudge = r.Grudges.Find(g => g.Against == b);
                    if (grudge != null) { p = grudge.Motive == Motive.Claim ? 0.18 : 0.14; motive = grudge.Motive; cause = grudge.Event; }
                    else if (ruler.Claim == b) { p = 0.15; motive = Motive.Claim; cause = ruler.ClaimFrom; }
                    else if (r.Faith != o.Faith && (ruler.Traits & Trait.Pious) != 0) { p = 0.05; motive = Motive.Faith; cause = Faiths[r.Faith].Event >= 0 ? Faiths[r.Faith].Event : Faiths[o.Faith].Event; }
                    else
                    {
                        var ore = Reach(a, b).Find(t => Land.Districts[t.District].Ore != Ore.None);
                        if (ore != null && (ruler.Traits & Trait.Greedy) != 0) { p = 0.05; motive = Motive.Ore; cause = ore.Born; }
                        else { p = (ruler.Traits & (Trait.Bold | Trait.Greedy | Trait.Cruel)) != 0 ? 0.035 : 0.01; cause = r.Change; }
                    }
                    p *= Settings.Warlike * Mathf.Clamp(Strength(a) / Mathf.Max(1f, Strength(b)), 0.25f, 1.8f);
                    if ((ruler.Traits & Trait.Careful) != 0) p *= 0.4;
                    if (!Chance(p)) continue;
                    var e = Add(Kind.War, cause, r.Change);
                    e.A = r.Ruler; e.B = o.Ruler; e.Realm = a; e.Realm2 = b; e.M = (int)motive; e.District = Towns[o.Capital].District;
                    if (grudge != null) { e.Town = grudge.Town; r.Grudges.Remove(grudge); }
                    var war = new War { Id = AllWars.Count, Attacker = a, Defender = b, Start = Year, Length = 1 + random.Next(5), Event = e.Id, Last = e.Id };
                    wars.Add(war); AllWars.Add(war);
                    break;
                }
            }
            foreach (var war in wars.ToArray())
            {
                // A fall in one war ends the others of the fallen
                if (!wars.Contains(war)) continue;
                Fight(war);
                var a = Realms[war.Attacker]; var d = Realms[war.Defender];
                if (!a.Alive || !d.Alive) { wars.Remove(war); continue; }
                if (Year - war.Start + 1 < war.Length) continue;
                var e = Add(Kind.Peace, war.Event, war.Last);
                e.A = a.Ruler; e.B = d.Ruler; e.Realm = a.Id; e.Realm2 = d.Id; e.N = Year - war.Start + 1; e.M = war.Taken; e.District = Towns[d.Capital].District;
                a.Truce = d.Truce = Year + 5 + random.Next(9);
                wars.Remove(war);
                var winner = Persons[a.Ruler];
                if (war.Taken > 0 && (winner.Traits & Trait.Bold) != 0 && Chance(0.5)) Make(ThingKind.Sword, winner, e.Id);
                if (Chance(0.3))
                    foreach (int id in winner.Children)
                    {
                        var son = Persons[id];
                        if (!son.Alive || Year - son.Born < 17 || Rules(son) || son.Spouse >= 0 && Persons[son.Spouse].Alive) continue;
                        var match = Abroad(son);
                        if (match != null && Persons[d.Ruler].Children.Contains(match.Id)) { Wed(son, match, e.Id); break; }
                    }
            }
        }

        void Fight(War war)
        {
            var a = Realms[war.Attacker]; var d = Realms[war.Defender];
            if (!a.Alive || !d.Alive) return;
            var targets = Reach(a.Id, d.Id);
            if (targets.Count == 0) return;
            // The weakest place within reach, or the one the war is about
            var town = targets[random.Next(targets.Count)];
            foreach (var t in targets) if (t.Pop < town.Pop && Chance(0.5)) town = t;
            var district = Land.Districts[town.District];
            var attacker = Persons[a.Ruler]; var defender = Persons[d.Ruler];
            float push = Strength(a.Id) * (0.5f + (float)random.NextDouble()) * ((attacker.Traits & Trait.Bold) != 0 ? 1.2f : 1f);
            float hold = Strength(d.Id) * (0.5f + (float)random.NextDouble()) * (town.Walls >= 0 ? 1.35f : 1f) * (district.High ? 1.25f : 1f) * ((defender.Traits & Trait.Cunning) != 0 ? 1.15f : 1f);
            Event e;
            if (push > hold * 0.85f)
            {
                e = Add(Kind.Taken, war.Event, town.Walls >= 0 ? town.Walls : -1);
                e.A = a.Ruler; e.B = d.Ruler; e.Town = town.Id; e.Realm = a.Id; e.Realm2 = d.Id; e.District = district.Id;
                bool sack = (attacker.Traits & (Trait.Cruel | Trait.Greedy)) != 0 && Chance(0.5);
                e.M = sack ? 1 : 0;
                e.N = Kill(town, sack ? 0.2f : 0.06f);
                Give(e, district.Id, a.Id);
                foreach (int n in district.Near) if (Owner[n] == d.Id && TownIn[n] < 0) Give(e, n, a.Id);
                town.Taken = town.Hurt = e.Id; town.Held = Year;
                war.Taken++; war.Last = e.Id;
                Resent(d, a.Id, Motive.Revenge, e.Id, town.Id);
                if (sack)
                    foreach (var thing in Things)
                        if (thing.Now.holder == Holder.Town && thing.Now.id == town.Id) Loot(thing, a.Ruler, e.Id);
                if (d.Capital == town.Id)
                {
                    if ((attacker.Traits & Trait.Greedy) != 0 || Chance(0.5))
                        foreach (var thing in Things)
                            if (thing.Now.holder == Holder.Person && thing.Now.id == d.Ruler && thing.Kind != ThingKind.Crown && Chance(0.6)) Loot(thing, a.Ruler, e.Id);
                    int next = Biggest(d.Id);
                    if (next >= 0) d.Capital = next; else Fall(d, a, e.Id);
                }
            }
            else
            {
                e = Add(Kind.Battle, war.Event);
                e.A = a.Ruler; e.B = d.Ruler; e.Town = town.Id; e.Realm = a.Id; e.Realm2 = d.Id; e.District = district.Id;
                e.N = Kill(town, 0.03f);
                town.Hurt = e.Id; war.Last = e.Id;
            }
            foreach (var p in new[] { attacker, defender })
                if (p.Alive && Year - p.Born >= 16 && Year - p.Born < 65 && Chance((p.Traits & Trait.Bold) != 0 ? 0.07 : 0.025)) Die(p, Fate.Battle, e.Id);
        }

        void Fall(Realm realm, Realm victor, int cause)
        {
            var last = Persons[realm.Ruler];
            var e = Add(Kind.Fallen, cause);
            e.Realm = realm.Id; e.Realm2 = victor?.Id ?? -1; e.District = Towns[realm.Capital].District; e.Town = realm.Capital;
            if (last.Alive) { e.A = last.Id; Unseat(last); }
            e.N = Year - (realm.Born >= 0 ? Events[realm.Born].Year : realm.Founded);
            realm.Fell = Year; realm.End = e.Id;
            for (int d = 0; d < Owner.Length; d++) if (Owner[d] == realm.Id) Give(e, d, victor?.Id ?? -1);
            // Those who lost it do not forget
            if (last.Alive) { last.Claim = realm.Id; last.ClaimFrom = e.Id; }
            foreach (int id in last.Children) if (Persons[id].Alive) { Persons[id].Claim = realm.Id; Persons[id].ClaimFrom = e.Id; }
            if (victor != null)
                foreach (var thing in Things)
                    if (thing.Now.holder == Holder.Person && thing.Now.id == last.Id) Loot(thing, victor.Ruler, e.Id);
            wars.RemoveAll(w => w.Attacker == realm.Id || w.Defender == realm.Id);
            foreach (var r in Realms) r.Grudges.RemoveAll(g => g.Against == realm.Id);
        }

        /// <summary> Far towns rise against a weak crown, the heirs of a fallen one come back and names change with their owners </summary>
        void Unrest()
        {
            int realms = Realms.Count, alive = 0;
            foreach (var r in Realms) if (r.Alive) alive++;
            for (int i = 0; i < realms; i++)
            {
                var r = Realms[i];
                if (r.Alive) { Rise(r, ref alive); continue; }
                if (Year - r.Fell > 80 || Year - r.Fell < 9 || r.Returns > 0 || alive >= 13) continue;
                foreach (var p in Persons)
                {
                    int age = Year - p.Born;
                    if (!p.Alive || p.Claim != i || age < 17 || age > 55 || Rules(p) || !Chance(0.018)) continue;
                    Town home = null;
                    foreach (var t in Towns)
                        if (t.Alive && PeopleOf(t) == r.People && (home == null || t.Id == r.Capital || home.Id != r.Capital && t.Pop > home.Pop)) home = t;
                    if (home == null) break;
                    int holder = Owner[home.District];
                    if (holder >= 0 && Realms[holder].Capital == home.Id) break;
                    var e = Add(Kind.Restored, p.ClaimFrom, holder >= 0 ? Realms[holder].Change : -1, home.Taken);
                    r.Fell = -1; r.End = -1; r.Returns++; r.Capital = home.Id; r.Color = Colour(); r.Truce = Year + 2; r.Change = r.Born = e.Id;
                    if (p.House < 0) NewHouse(p);
                    Enthrone(r, p);
                    p.Claim = -1;
                    e.A = p.Id; e.Town = home.Id; e.Realm = i; e.Realm2 = holder; e.District = home.District; e.N = Year - Events[p.ClaimFrom].Year;
                    Give(e, home.District, i);
                    foreach (int n in Land.Districts[home.District].Near) if (Owner[n] == holder && (TownIn[n] < 0 || PeopleOf(Towns[TownIn[n]]) == r.People) && (holder < 0 || TownIn[n] != Realms[holder].Capital)) Give(e, n, i);
                    if (holder >= 0) Resent(Realms[holder], i, Motive.Revenge, e.Id, home.Id);
                    alive++;
                    break;
                }
            }
            foreach (var t in Towns)
            {
                if (!t.Alive) continue;
                int realm = Owner[t.District];
                if (realm < 0 || Realms[realm].People == PeopleOf(t)) continue;
                if (t.Held == 0) { t.Held = Year; continue; }
                if (Year - t.Held < 55 || !Chance(0.015)) continue;
                var e = Add(Kind.Renamed, t.Taken >= 0 ? t.Taken : t.Born);
                e.Town = t.Id; e.Realm = realm; e.District = t.District; e.N = t.Names.Count - 1;
                t.Names.Add((Year, Realms[realm].People, Tongues[Realms[realm].People].Root(random, 0)));
                t.Held = 0;
            }
        }

        void Rise(Realm r, ref int alive)
        {
            if (alive >= 13 || r.Change < 0) return;
            var ruler = Persons[r.Ruler];
            int held = 0;
            foreach (var t in Towns) if (t.Alive && Owner[t.District] == r.Id) held++;
            bool weak = Year - Events[r.Change].Year < 5 && r.Change != r.Born, hated = (ruler.Traits & Trait.Cruel) != 0, wide = held > 16;
            if (!weak && !hated && !wide || !Chance((weak || hated ? 0.035 : 0.012) * (wide ? 1.8 : 1.0) * Settings.Warlike)) return;
            Town far = null; int count = 0;
            Vector2 seat = Land.Web.At[Towns[r.Capital].Node];
            foreach (var t in Towns)
            {
                if (!t.Alive || Owner[t.District] != r.Id) continue;
                count++;
                if (t.Id != r.Capital && t.Pop > 600 && (far == null || Vector2.Distance(Land.Web.At[t.Node], seat) > Vector2.Distance(Land.Web.At[far.Node], seat))) far = t;
            }
            if (count < 4 || far == null) return;
            var lord = Born(PeopleOf(far), Chance(0.25), Year - 22 - random.Next(20), -1);
            NewHouse(lord);
            var realm = NewRealm(far, lord);
            var e = Add(Kind.Revolt, r.Change);
            e.A = lord.Id; e.Town = far.Id; e.Realm = realm.Id; e.Realm2 = r.Id; e.District = far.District; e.M = hated ? 1 : 0;
            realm.Born = realm.Change = e.Id;
            Give(e, far.District, realm.Id);
            float limit = Vector2.Distance(Land.Web.At[far.Node], seat) * 0.6f;
            foreach (int n in Land.Districts[far.District].Near)
                if (Owner[n] == r.Id && TownIn[n] != r.Capital && Vector2.Distance(Land.Web.At[Land.Districts[n].Seat], seat) > limit) Give(e, n, realm.Id);
            Resent(r, realm.Id, Motive.Revenge, e.Id, far.Id);
            Make(ThingKind.Banner, lord, e.Id);
            alive++;
        }
    }
}
