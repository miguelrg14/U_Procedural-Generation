// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary> Crowns and the families that wear them: who is born, who marries whom and who comes after whom </summary>
    public sealed partial class History
    {
        public const int Colours = 14;

        public bool Rules(Person p) => p.Realm >= 0 && Realms[p.Realm].Alive && Realms[p.Realm].Ruler == p.Id;

        /// <summary> Somebody whose children are worth counting: who has worn a crown, or is the child of one who has </summary>
        bool Matters(Person p) => p.Realm >= 0 || p.Father >= 0 && Persons[p.Father].Realm >= 0 || p.Mother >= 0 && Persons[p.Mother].Realm >= 0;

        void Unseat(Person p)
        {
            var last = p.Reigns[p.Reigns.Count - 1];
            p.Reigns[p.Reigns.Count - 1] = (last.realm, last.from, Year);
        }

        Person Born(int people, bool female, int year, int house, int father = -1, int mother = -1)
        {
            var p = new Person { Id = Persons.Count, People = people, Female = female, Born = year, House = house, Father = father, Mother = mother, Root = Tongues[people].Root(random, female ? 3 : 2) };
            // Two sides of their nature, that do not contradict each other
            int first = random.Next(8), second = (first + 2 + random.Next(5)) % 8;
            if ((first ^ second) == 1 || first + second == 6 && (first == 2 || second == 2)) second = (second + 2) % 8;
            p.Traits = (Trait)(1 << first) | (Trait)(1 << second);
            Persons.Add(p);
            return p;
        }

        House NewHouse(Person founder)
        {
            var h = new House { Id = Houses.Count, People = founder.People, Founder = founder.Id, Root = Tongues[founder.People].Root(random, 4), ArmsSeed = random.Next() };
            Houses.Add(h);
            founder.House = h.Id;
            return h;
        }

        int Colour()
        {
            var taken = new int[Colours];
            foreach (var r in Realms) if (r.Alive) taken[r.Color] += 100; else if (Year - r.Fell < 30) taken[r.Color]++;
            int start = Realms.Count % Colours, best = start;
            for (int k = 0; k < Colours; k++) { int c = (start + k) % Colours; if (taken[c] < taken[best]) best = c; }
            return best;
        }

        Realm NewRealm(Town capital, Person ruler)
        {
            int people = PeopleOf(capital);
            var r = new Realm { Id = Realms.Count, People = people, Capital = capital.Id, Founded = Year, Root = Tongues[people].Root(random, 4), Color = Colour(), Faith = capital.Faith, House = ruler.House, Truce = Year + 3 };
            Realms.Add(r);
            Enthrone(r, ruler);
            return r;
        }

        void Enthrone(Realm r, Person p)
        {
            r.Ruler = p.Id; r.House = p.House;
            r.Rulers.Add(p.Id);
            p.Realm = r.Id; p.Reigns.Add((r.Id, Year, -1));
            int same = 1;
            foreach (int id in r.Rulers) if (id != p.Id && NameOf(Persons[id]) == NameOf(p)) same++;
            p.Regnal = same;
        }

        /// <summary> A town with nobody over it swears to a neighbour of its own people, or crowns somebody of its own </summary>
        void Crown()
        {
            int alive = 0;
            foreach (var r in Realms) if (r.Alive) alive++;
            int count = Towns.Count;
            for (int i = 0; i < count; i++)
            {
                var t = Towns[i];
                if (!t.Alive || t.Pop < 650 || Owner[t.District] >= 0) continue;
                int people = PeopleOf(t);
                Realm near = null;
                foreach (int n in Land.Districts[t.District].Near)
                    if (Owner[n] >= 0 && Realms[Owner[n]].People == people) { near = Realms[Owner[n]]; break; }
                if (near != null)
                {
                    if (!Chance(0.15)) continue;
                    var join = Add(Kind.Joined, near.Born);
                    join.Town = t.Id; join.Realm = near.Id; join.District = t.District; join.A = near.Ruler;
                    Give(join, t.District, near.Id);
                    continue;
                }
                bool first = true;
                foreach (var r in Realms) if (r.Alive && r.People == people) first = false;
                if (alive >= 11 || !Chance(first ? 0.12 : 0.02)) continue;
                var ruler = Born(people, Chance(0.3), Year - 22 - random.Next(20), -1);
                NewHouse(ruler);
                var realm = NewRealm(t, ruler);
                var e = Add(Kind.Crowned, t.Born);
                e.A = ruler.Id; e.Town = t.Id; e.Realm = realm.Id; e.District = t.District;
                realm.Born = e.Id; realm.Change = e.Id;
                Give(e, t.District, realm.Id);
                foreach (int n in Land.Districts[t.District].Near) if (Owner[n] < 0 && TownIn[n] < 0) Give(e, n, realm.Id);
                Make(ThingKind.Crown, ruler, e.Id);
                alive++;
            }
        }

        void Lives()
        {
            int count = Persons.Count;
            for (int i = 0; i < count; i++)
            {
                var p = Persons[i];
                if (!p.Alive) continue;
                int age = Year - p.Born;
                double death = age < 1 ? 0 : age < 6 ? 0.02 : age < 40 ? 0.007 : age < 55 ? 0.018 : age < 68 ? 0.045 : age < 80 ? 0.12 : 0.3;
                if (Chance(death)) { Die(p, age < 45 ? Fate.Sickness : age < 60 && Chance(0.4) ? Fate.Sickness : Fate.Age, -1); continue; }
                bool single = p.Spouse < 0 || !Persons[p.Spouse].Alive;
                if (single && age >= 17 && age < 42 && Matters(p) && Chance(Rules(p) ? 0.35 : 0.14)) Match(p);
                if (p.Female && !single && age >= 17 && age <= 42) Child(p);
            }
        }

        void Match(Person p)
        {
            var other = Chance(0.55) ? Abroad(p) : null;
            if (other == null)
            {
                other = Born(p.People, !p.Female, Math.Min(Year - 17, p.Born - 4 + random.Next(9)), -1);
                Wed(p, other, -1);
            }
            else Wed(p, other, -1);
        }

        /// <summary> A son or daughter of another crown, of the right age, not at war with this one </summary>
        Person Abroad(Person p)
        {
            var can = new List<Person>();
            foreach (var r in Realms)
            {
                if (!r.Alive || r.House == p.House) continue;
                foreach (int id in Persons[r.Ruler].Children)
                {
                    var o = Persons[id];
                    int age = Year - o.Born;
                    if (o.Alive && o.Female != p.Female && age >= 17 && age < 40 && Math.Abs(o.Born - p.Born) <= 14 && (o.Spouse < 0 || !Persons[o.Spouse].Alive) && !Rules(o) && o.House != p.House) can.Add(o);
                }
            }
            return can.Count == 0 ? null : Any(can);
        }

        void Wed(Person a, Person b, int cause)
        {
            a.Spouse = b.Id; b.Spouse = a.Id;
            // Only a match between two houses, or a crowned head's, is news
            if (b.House >= 0 && a.House >= 0 || Rules(a) || Rules(b))
            {
                var e = Add(Kind.Marriage, cause, a.BornEvent, b.BornEvent);
                e.A = a.Id; e.B = b.Id; e.Realm = Rules(a) ? a.Realm : Rules(b) ? b.Realm : -1;
                a.Wed = b.Wed = e.Id;
            }
            else a.Wed = b.Wed = cause;
        }

        void Child(Person mother)
        {
            var father = Persons[mother.Spouse];
            if (!father.Alive || father.Female || !Matters(mother) && !Matters(father)) return;
            bool crowned = Rules(mother) || Rules(father);
            if (mother.Children.Count >= (crowned ? 5 : 3) || !Chance(crowned ? 0.24 : 0.13)) return;
            foreach (int id in mother.Children) if (Persons[id].Born >= Year - 1) return;
            // The house of whoever rules, or else of whoever has one
            var head = Rules(mother) ? mother : Rules(father) ? father : Matters(mother) && !Matters(father) ? mother : father;
            if (head.House < 0) head = head == mother ? father : mother;
            var child = Born(head.People, Chance(0.49), Year, head.House, father.Id, mother.Id);
            // Named after somebody gone before, now and then: that is where the second and third of a name come from
            var line = head.Realm >= 0 ? Realms[head.Realm].Rulers : null;
            if (line != null && Chance(0.3))
            {
                var old = Persons[line[random.Next(line.Count)]];
                if (old.Female == child.Female && old.People == child.People && !mother.Children.Exists(c => Persons[c].Root == old.Root)) child.Root = old.Root;
            }
            mother.Children.Add(child.Id); father.Children.Add(child.Id);
            var outsider = head == mother ? father : mother;
            if (outsider.House >= 0 && outsider.House != child.House && outsider.Father >= 0)
            {
                var from = Persons[outsider.Father].Realm >= 0 ? Persons[outsider.Father] : Persons[outsider.Mother];
                if (from.Realm >= 0 && from.Realm != head.Realm) { child.Claim = from.Realm; child.ClaimFrom = mother.Wed; }
            }
            child.BornEvent = mother.Wed;
            if (!crowned) return;
            var e = Add(Kind.Birth, mother.Wed);
            e.A = child.Id; e.B = mother.Id; e.C = father.Id; e.Realm = head.Realm;
            child.BornEvent = e.Id;
        }

        void Die(Person p, Fate fate, int cause)
        {
            bool ruled = Rules(p);
            p.Died = Year; p.Fate = fate;
            Event e = null;
            if (ruled || (fate == Fate.Battle || fate == Fate.Plague) && Matters(p))
            {
                e = Add(Kind.Death, cause, cause < 0 ? Realms[Math.Max(0, p.Realm)].Change : -1);
                e.A = p.Id; e.N = (int)fate; e.Realm = p.Realm;
                e.District = p.Realm >= 0 ? Towns[Realms[p.Realm].Capital].District : -1;
            }
            if (fate == Fate.Battle && cause >= 0 && Events[cause].District >= 0)
                foreach (var thing in Things)
                    if (thing.Now.holder == Holder.Person && thing.Now.id == p.Id && Chance(0.5)) Lose(thing, Events[cause].District, e?.Id ?? cause);
            if (ruled) { Unseat(p); Succeed(Realms[p.Realm], e); }
            // Whatever is still theirs goes to somebody, or stays where they lived
            foreach (var thing in Things)
            {
                if (thing.Now.holder != Holder.Person || thing.Now.id != p.Id) continue;
                Person heir = null;
                foreach (int id in p.Children) if (Persons[id].Alive) { heir = Persons[id]; break; }
                if (heir == null && p.Spouse >= 0 && Persons[p.Spouse].Alive) heir = Persons[p.Spouse];
                if (heir != null) Hand(thing, Holder.Person, heir.Id, e?.Id ?? -1);
                else
                {
                    int town = p.Realm >= 0 && Towns[Realms[p.Realm].Capital].Alive ? Realms[p.Realm].Capital : AnyTown();
                    if (town >= 0) Hand(thing, Holder.Town, town, e?.Id ?? -1); else Lose(thing, 0, e?.Id ?? -1);
                }
            }
        }

        int AnyTown() { foreach (var t in Towns) if (t.Alive) return t.Id; return -1; }

        /// <summary> Who comes after: a child, a grandchild, a brother or sister, a niece or nephew, or whoever can take it </summary>
        Person Heir(Person old)
        {
            Person Eldest(List<int> ids)
            {
                Person best = null;
                foreach (int id in ids)
                {
                    var o = Persons[id];
                    if (o.Alive && !Rules(o) && o.Id != old.Id && (best == null || o.Born < best.Born)) best = o;
                }
                return best;
            }
            var found = Eldest(old.Children);
            if (found != null) return found;
            foreach (int c in old.Children) if ((found = Eldest(Persons[c].Children)) != null) return found;
            var kin = old.Father >= 0 ? Persons[old.Father].Children : null;
            if (kin == null) return null;
            if ((found = Eldest(kin)) != null) return found;
            foreach (int c in kin) if (c != old.Id && (found = Eldest(Persons[c].Children)) != null) return found;
            return null;
        }

        void Succeed(Realm realm, Event death)
        {
            var old = Persons[realm.Ruler];
            var heir = Heir(old);
            Person claimant = null;
            foreach (var p in Persons)
                if (p.Alive && p.Claim == realm.Id && p != heir && Year - p.Born >= 16 && p.House != old.House) { claimant = p; if (!Rules(p)) break; }
            bool usurped = false;
            // A child on the throne tempts whoever is near it
            if (heir != null && Year - heir.Born < 14 && Chance(0.25)) usurped = true;
            if (heir == null && claimant != null && !Rules(claimant)) heir = claimant;
            else if (heir == null || usurped)
            {
                var lord = Born(realm.People, Chance(0.2), Year - 25 - random.Next(20), -1);
                NewHouse(lord);
                usurped = true;
                if (heir != null) { heir.Claim = realm.Id; heir.ClaimFrom = death.Id; }
                heir = lord;
            }
            var e = Add(usurped ? Kind.Usurped : Kind.Succession, death.Id, heir == claimant ? heir.ClaimFrom : -1);
            e.A = heir.Id; e.Late = old.Id; e.Realm = realm.Id; e.District = Towns[realm.Capital].District;
            if (heir.House < 0) NewHouse(heir);
            Enthrone(realm, heir);
            heir.BornEvent = heir.BornEvent < 0 ? e.Id : heir.BornEvent;
            realm.Change = e.Id;
            if (claimant != null && claimant != heir && Rules(claimant))
                Resent(Realms[claimant.Realm], realm.Id, Motive.Claim, claimant.ClaimFrom >= 0 ? claimant.ClaimFrom : e.Id);
            foreach (var thing in Things)
                if (thing.Now.holder == Holder.Person && thing.Now.id == old.Id)
                {
                    var pass = Add(Kind.Passed, e.Id);
                    pass.Thing = thing.Id; pass.A = heir.Id; pass.Late = old.Id; pass.Realm = realm.Id;
                    Hand(thing, Holder.Person, heir.Id, pass.Id);
                }
        }

        void Resent(Realm who, int against, Motive motive, int ev, int town = -1)
        {
            who.Grudges.RemoveAll(g => g.Against == against);
            who.Grudges.Add(new Grudge { Against = against, Motive = motive, Event = ev, Town = town });
        }
    }
}
