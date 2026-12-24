// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;

namespace ProcGen.Chronicle
{
    public enum Page { None, Person, Town, Realm, Thing, Faith, Why, Year }

    /// <summary> A piece of a sentence: plain words, or a name that has a page of its own </summary>
    public struct Span
    {
        public string Text;
        public Page Page;
        public int Id;
        public Span(string text, Page page = Page.None, int id = -1) { Text = text; Page = page; Id = id; }
    }

    /// <summary> Puts the records into sentences, with the names as they were said at the time </summary>
    public sealed class Writer
    {
        readonly History h;
        public Writer(History history) => h = history;

        string River(Event e)
        {
            var stream = h.StreamBy(e.Town);
            return stream == null ? "the river" : "the river " + h.NameOf(stream, e.Year);
        }

        /// <summary> Thousands with a comma whatever the language of the computer </summary>
        public static string Grouped(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        public static string Count(int n, string one, string many) => n == 1 ? "1 " + one : Grouped(n) + " " + many;

        static readonly string[] Numbers = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
        static string Spelled(int n, string one, string many) => (n >= 0 && n < Numbers.Length ? Numbers[n] : Grouped(n)) + " " + (n == 1 ? one : many);

        static string Roman(int n)
        {
            var s = new StringBuilder();
            foreach (var (v, r) in new[] { (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") })
                while (n >= v) { s.Append(r); n -= v; }
            return s.ToString();
        }

        /// <summary> The name, with its number if others of the same name wore that crown before </summary>
        public string Short(Person p) => p.Regnal > 1 ? h.NameOf(p) + " " + Roman(p.Regnal) : h.NameOf(p);

        /// <summary> What they were called in a year: by their crown if they wore one then, else by their house </summary>
        public string Full(Person p, int year)
        {
            foreach (var (realm, from, to) in p.Reigns)
                if (from <= year && (to < 0 || year <= to)) return (p.Female ? "Queen " : "King ") + Short(p) + " of " + h.NameOf(h.Realms[realm], year);
            if (p.House >= 0) return h.NameOf(p) + " of the house of " + h.NameOf(h.Houses[p.House]);
            return p.Realm >= 0 ? Short(p) : h.NameOf(p);
        }

        public string Name(Thing t)
        {
            string name = h.Tongues[t.People].Say(t.Root, t.Made);
            return t.Kind switch { ThingKind.Crown => "the Crown of " + name, ThingKind.Sword => "the Sword of " + name, ThingKind.Relic => "the Lamp of " + name, ThingKind.Horn => "the Horn of " + name, _ => "the Banner of " + name };
        }

        public string Name(Faith f)
        {
            if (f.Event < 0) return "the old gods of the " + h.Folk[f.People];
            string name = h.Tongues[f.People].Say(f.Root, f.Born);
            return (f.Form switch { 0 => "the Way of ", 1 => "the Light of ", 2 => "the Rite of ", _ => "the Word of " }) + name;
        }

        /// <summary> How one was to the other: his daughter, her brother </summary>
        public string Kin(Person of, Person who)
        {
            string relation = Relation(of, who);
            return relation == null ? null : (of.Female ? "her " : "his ") + relation;
        }

        public string Relation(Person of, Person who)
        {
            if (who.Father == of.Id || who.Mother == of.Id) return who.Female ? "daughter" : "son";
            foreach (int c in of.Children) if (who.Father == c || who.Mother == c) return who.Female ? "granddaughter" : "grandson";
            if (of.Father >= 0 && who.Father == of.Father) return who.Female ? "sister" : "brother";
            if (of.Father >= 0 && who.Father >= 0 && h.Persons[who.Father].Father == of.Father || of.Mother >= 0 && who.Mother >= 0 && h.Persons[who.Mother].Mother == of.Mother)
                return who.Female ? "niece" : "nephew";
            return null;
        }

        static readonly string[][] Templates = new string[System.Enum.GetValues(typeof(Kind)).Length][];
        static void T(Kind k, params string[] ways) => Templates[(int)k] = ways;

        static Writer()
        {
            T(Kind.Settled, "{n:soul} of the {P} raised the first roofs of {T}.", "The {P} came to rest at {T}, {n:soul} strong.", "At {T} the {P} drove their first stakes, {n:soul} in all.");
            T(Kind.Founded, "Crowded at home, {n:soul} left {U} and founded {T}.", "{T} was founded by {n:soul} who went out from {U} in search of land.", "{U} had grown full, and {n:soul} set off to build {T}.");
            T(Kind.Crowned, "The elders of {T} crowned {a}, and the realm of {R} began.", "At {T}, {a} took the title of first ruler of {R}.", "{T} raised {a} on a shield and called the land {R}.");
            T(Kind.Joined, "{T} swore loyalty to {R}.", "The people of {T} placed themselves under the crown of {R}.");
            T(Kind.Birth, "{B} and {C} had a {child}, {a}.", "A {child} named {a} was born to {B} and {C}.");
            T(Kind.Marriage, "{A} married {B}.", "{A} and {B} were wed.", "There was feasting when {A} took {B} in marriage.");
            T(Kind.Road, "Merchants wore a road between {T} and {U}.", "A road was laid from {T} to {U} for the sake of trade.", "Carts began to travel between {T} and {U}, and a road was made.");
            T(Kind.Fire, "Fire ran through {T} and took {n:life}.", "Much of {T} burned, at the cost of {n:life}.");
            T(Kind.Famine, "The harvest failed around {T}, and hunger took {n:life}.", "Drought parched the fields of {T}; {n:soul} starved.");
        }

        public List<Span> Sentence(Event e)
        {
            var list = new List<Span>();
            string template = Choose(e);
            var plain = new StringBuilder();
            void Flush() { if (plain.Length > 0) { list.Add(new Span(plain.ToString())); plain.Clear(); } }
            for (int i = 0; i < template.Length; i++)
            {
                if (template[i] != '{') { plain.Append(template[i]); continue; }
                int end = template.IndexOf('}', i);
                string key = template.Substring(i + 1, end - i - 1);
                i = end;
                var span = Fill(key, e);
                if (span.Page == Page.None) plain.Append(span.Text);
                else { Flush(); list.Add(span); }
            }
            Flush();
            // A sentence begins with a capital, even when it begins with "the"
            var first = list[0];
            first.Text = char.ToUpperInvariant(first.Text[0]) + first.Text.Substring(1);
            list[0] = first;
            return list;
        }

        public string Line(Event e)
        {
            var s = new StringBuilder();
            foreach (var span in Sentence(e)) s.Append(span.Text);
            return s.ToString();
        }

        Span Fill(string key, Event e)
        {
            Person P(int id) => h.Persons[id];
            Span Who(int id, bool full) => new Span(full ? Full(P(id), e.Year) : Short(P(id)), Page.Person, id);
            Span Place(int id, int year) => new Span(h.NameOf(h.Towns[id], year), Page.Town, id);
            Span Crown(int id) => new Span(h.NameOf(h.Realms[id], e.Year), Page.Realm, id);
            switch (key)
            {
                case "A": return Who(e.A, true);
                case "B": return Who(e.B, true);
                case "C": return Who(e.C, true);
                case "a": return Who(e.A, false);
                case "b": return Who(e.B, false);
                case "l": return Who(e.Late, false);
                case "T": return Place(e.Town, e.Year);
                case "U": return Place(e.Town2, e.Year);
                case "was": return Place(e.Town, e.Year - 1);
                case "R": return Crown(e.Realm);
                case "S": return Crown(e.Realm2);
                case "O": return new Span(Name(h.Things[e.Thing]), Page.Thing, e.Thing);
                case "F": return new Span(Name(h.Faiths[e.Faith >= 0 ? e.Faith : h.Realms[e.Realm].Faith]), Page.Faith, e.Faith >= 0 ? e.Faith : h.Realms[e.Realm].Faith);
                case "P": return new Span(h.Folk[e.M]);
                case "n:soul": return new Span(Count(e.N, "soul", "souls"));
                case "n:life": return new Span(Count(e.N, "life", "lives"));
                case "n:died": return new Span(e.N == 1 ? "1 person died" : Grouped(e.N) + " people died");
                case "n:years": return new Span(Spelled(e.N, "year", "years"));
                case "n:age": return new Span((e.Year - P(e.A).Born).ToString());
                case "m:towns": return new Span(Spelled(e.M, "town", "towns"));
                case "m:reached": return new Span(Spelled(e.M - 1, "other town", "other towns"));
                case "child": return new Span(P(e.A).Female ? "daughter" : "son");
                case "kin": return new Span(Kin(P(e.Late), P(e.A)));
                case "rel": return new Span(Relation(P(e.Late), P(e.A)));
                case "their": return new Span(P(e.A).Female ? "her" : "his");
                default: return new Span("{" + key + "}");
            }
        }

        string Choose(Event e)
        {
            int way = (int)((uint)(e.Id * 2654435761u) >> 16);
            string Of(params string[] ways) => ways[way % ways.Length];
            var fixedWays = Templates[(int)e.Kind];
            switch (e.Kind)
            {
                case Kind.Founded:
                    return e.M == 1 ? Of("After the troubles at {U}, {n:soul} moved away and founded {T}.", "Fleeing the misfortunes of {U}, {n:soul} made a new home at {T}.") : Of(fixedWays);
                case Kind.Abandoned:
                    return e.Town2 >= 0 ? Of("{T} was given up, and those who remained went to live at {U}.", "The hearths of {T} went cold; its last families moved to {U}.")
                        : Of("The last people of {T} left, and the place fell into ruin.", "{T} was abandoned to the wind and the crows.");
                case Kind.Death:
                    return (Fate)e.N switch
                    {
                        Fate.Battle => Of("{A} was killed in battle at the age of {n:age}.", "{A} fell sword in hand, aged {n:age}."),
                        Fate.Plague => Of("The plague carried off {A} at the age of {n:age}.", "{A} died of the plague, aged {n:age}."),
                        Fate.Age => Of("{A} died of old age at {n:age}.", "Full of years, {A} died at the age of {n:age}."),
                        _ => Of("{A} fell sick and died at the age of {n:age}.", "A fever took {A} at {n:age}."),
                    };
                case Kind.Succession:
                {
                    var old = h.Persons[e.Late]; var heir = h.Persons[e.A];
                    if (Kin(old, heir) != null) return Of("{a}, {rel} of {l}, took up the crown of {R}.", "The crown of {R} passed from {l} to {kin}, {a}.", "{R} hailed {a}, {rel} of the late {l}.");
                    return Of("No child of {l} could take the crown of {R}, so it went to {a} by right of blood.", "After {l}, {a} claimed the crown of {R} by blood and was given it.");
                }
                case Kind.Usurped:
                    return Of("After the death of {l}, {a} seized the throne of {R}.", "{a} brushed aside the kin of {l} and took {R} for {their} own house.", "With {l} gone, the lords of {R} set {a} on the throne.");
                case Kind.War:
                    return (Motive)e.M switch
                    {
                        Motive.Claim => Of("{A} marched against {S}, claiming its crown by right of blood.", "Declaring that {S} was {their} rightful inheritance, {A} went to war."),
                        Motive.Revenge => e.Town >= 0 ? Of("To avenge the loss of {T}, {A} declared war on {S}.", "{A} had not forgotten {T}, and marched against {S}.")
                            : Of("To settle an old wrong, {A} declared war on {S}.", "Old grievances led {A} to march against {S}."),
                        Motive.Ore => Of("{A} coveted the mines of {S} and went to war for them.", "Greed for the ore of {S} moved {A} to take up arms."),
                        Motive.Faith => Of("{A} took up arms against {S} in the name of {F}.", "For the glory of {F}, {A} declared war on {S}."),
                        Motive.Relic => Of("{A} demanded the treasure that {S} had found, and war followed.", "Because {S} would not give back what was found, {A} went to war."),
                        _ => Of("{A} went to war against {S}, hungry for land and glory.", "{A} saw a chance to grow and marched against {S}.", "Without much pretext, {A} invaded {S}."),
                    };
                case Kind.Battle:
                    return Of("The army of {R} was thrown back from {T}.", "{S} held {T} against the host of {R}.", "{R} attacked {T}, but its defenders did not yield.");
                case Kind.Taken:
                    return e.M == 1 ? Of("{R} stormed {T} and sacked it; {n:died}.", "{T} was put to the torch by the soldiers of {R}, and {n:died}.")
                        : Of("{T} fell to the army of {R}.", "{R} took {T} from {S}.", "After a siege, {T} opened its gates to {R}.");
                case Kind.Peace:
                    return e.M > 0 ? Of("After {n:years} of war, {R} and {S} made peace, and {R} kept {m:towns}.", "{R} and {S} laid down their arms after {n:years}; {R} held on to {m:towns}.")
                        : Of("After {n:years} of fruitless war, {R} and {S} made peace.", "{R} and {S} made peace after {n:years}, with nothing gained.");
                case Kind.Fallen:
                    return e.Realm2 >= 0 ? Of("The realm of {R} came to an end after {n:years}, and {S} took its lands.", "After {n:years}, {R} was no more; its lands passed to {S}.")
                        : Of("The realm of {R} came to an end after {n:years}.", "After {n:years}, the crown of {R} was left with nobody to wear it.");
                case Kind.Revolt:
                    return e.M == 1 ? Of("Weary of a cruel master, {T} rose against {S} and crowned {a}, founding {R}.", "{T} threw off the harsh rule of {S}; under {a} it became the realm of {R}.")
                        : Of("While the throne of {S} was still new, {T} broke away and crowned {a}, founding {R}.", "{a} led {T} out of {S} and proclaimed the realm of {R}.");
                case Kind.Restored:
                    return Of("{n:years} after the fall, {a} raised the old banner at {T} and restored the realm of {R}.", "{a} returned to {T}, and {n:years} after its fall {R} had a crown again.");
                case Kind.Road:
                    return e.N == 1 ? Of("Ships began to ply between {T} and {U}.", "A sea lane was opened from {T} to {U}.") : Of(fixedWays);
                case Kind.Work:
                    return (WorkOf)e.M switch
                    {
                        WorkOf.Walls => Of("{T} raised walls against the next army.", "Stone walls were built around {T}."),
                        WorkOf.Bridge => Of($"A stone bridge was thrown across {River(e)} at {{T}}.", $"The people of {{T}} bridged {River(e)}."),
                        WorkOf.Tower => e.A >= 0 ? Of("{A} raised a tall tower at {T}.", "By order of {A}, a great tower rose over {T}.") : "A great tower rose over {T}.",
                        _ => Of("The people of {T} built a temple.", "After years of labour, {T} finished its temple."),
                    };
                case Kind.Plague:
                    return e.M > 1 ? Of("Plague broke out at {T} and spread to {m:reached}; {n:died}.", "A sickness landed at {T}, travelled the roads to {m:reached}, and {n:died}.")
                        : Of("Plague struck {T}, and {n:died}.", "A sickness swept {T}; {n:died}.");
                case Kind.Flood:
                    string water = River(e), Water = char.ToUpperInvariant(water[0]) + water.Substring(1);
                    return e.M == 1 ? $"{Water} rose, drowned part of {{T}} and swept away its bridge, at the cost of {{n:life}}." : Of($"{Water} rose over {{T}} and took {{n:life}}.", "Floods covered the streets of {T}, with the loss of {n:life}.");
                case Kind.Eruption:
                    return Of("The mountain by {T} burst open, and ash and fire took {n:life}.", "Fire poured from the mountain above {T}, at the cost of {n:life}.");
                case Kind.Faith:
                    return Of("{a}, a preacher of {T}, began to teach {F}.", "At {T}, amid the mourning, {a} first spoke of {F}.");
                case Kind.Converted:
                    return Of("{A} embraced {F}.", "{A} turned from the old ways and took up {F}.");
                case Kind.Made:
                    return h.Things[e.Thing].Kind switch
                    {
                        ThingKind.Crown => Of("{O} was wrought for {a}.", "Smiths made {O} for {a}."),
                        ThingKind.Sword => Of("{O} was forged for {a} to remember the war.", "After the war, {a} had {O} forged."),
                        ThingKind.Relic => Of("The faithful of {T} began to keep {O}.", "{O} was first lit at {T}, and the faithful kept it there."),
                        ThingKind.Horn => Of("{T} had {O} made for its new temple.", "{O} was cast for the temple of {T}."),
                        _ => Of("{a} had {O} sewn, and the rebels marched under it.", "{O} was first flown by {a}."),
                    };
                case Kind.Passed:
                    return Of("{O} passed from {l} to {a}.", "{a} received {O} from the dead hand of {l}.");
                case Kind.Looted:
                    return Of("{O} was carried off as spoil by {A}.", "Among the plunder, {A} took {O}.");
                case Kind.Lost:
                    return Of("{O} was lost, and nobody could say where.", "In the confusion {O} vanished.");
                case Kind.Found:
                    return e.A >= 0 ? Of("Lost for {n:years}, {O} came to light near {T}, and {a} claimed it.", "After {n:years} a ploughman near {T} turned up {O}, which {a} took for {their} own.")
                        : Of("Lost for {n:years}, {O} came to light near {T}.", "After {n:years}, {O} was dug up near {T}.");
                case Kind.Renamed:
                    return Of("In the mouths of its new masters, {was} became {T}.", "{was} was given a new name by its rulers: {T}.");
                default:
                    return Of(fixedWays);
            }
        }
    }
}
