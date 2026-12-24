// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace ProcGen.Chronicle
{
    [Serializable]
    public struct HistorySettings
    {
        public int Seed, Years, Peoples;
        /// <summary> How often the earth and the sky do harm, and how ready rulers are to fight: 1 is the usual </summary>
        public float Disasters, Warlike;
        public static HistorySettings Default => new HistorySettings { Seed = 7, Years = 400, Peoples = 5, Disasters = 1f, Warlike = 1f };
    }

    public enum Kind
    {
        Settled, Founded, Abandoned, Crowned, Joined, Birth, Marriage, Death, Succession, Usurped, War, Battle, Taken, Peace,
        Fallen, Revolt, Restored, Road, Work, Plague, Flood, Eruption, Famine, Fire, Faith, Converted, Made, Passed, Looted, Lost, Found, Renamed,
    }

    /// <summary> Why a war was begun </summary>
    public enum Motive { Ambition, Claim, Revenge, Ore, Faith, Relic }
    public enum Fate { Age, Sickness, Battle, Plague, Childbirth, Sack }
    public enum WorkOf { Walls, Bridge, Tower, Temple }
    public enum ThingKind { Crown, Sword, Relic, Horn, Banner }
    public enum Holder { Person, Town, Lost }

    [Flags]
    public enum Trait { Bold = 1, Careful = 2, Greedy = 4, Pious = 8, Just = 16, Cruel = 32, Cunning = 64, Generous = 128 }

    /// <summary> One thing that happened: who, where, how much and, above all, what brought it about </summary>
    public sealed class Event
    {
        public int Id, Year;
        public Kind Kind;
        /// <summary> People in it. Only those alive that year: the dead are only remembered, in <see cref="Late"/> </summary>
        public int A = -1, B = -1, C = -1, Late = -1;
        public int Town = -1, Town2 = -1, Realm = -1, Realm2 = -1, Thing = -1, Faith = -1, District = -1;
        /// <summary> A count or a sort: souls, a motive, a fate, a work, the years of a war </summary>
        public int N, M;
        public readonly List<int> Causes = new List<int>();
        /// <summary> Districts that change hands with this event, and to which realm (-1 nobody) </summary>
        public List<(int district, int realm)> Transfers;
    }

    public sealed class Town
    {
        public int Id, District, Node, Pop, Founded, Abandoned = -1, Faith, Held;
        public bool Port, River;
        public int Walls = -1, Bridge = -1, Tower = -1, Temple = -1;
        /// <summary> Its names: from which year, in which tongue and with what root </summary>
        public readonly List<(int year, int tongue, string root)> Names = new List<(int, int, string)>();
        /// <summary> The last event of each sort that befell it, to say what led to what </summary>
        public int Born = -1, Taken = -1, Hurt = -1;
        public bool Alive => Abandoned < 0;
    }

    public sealed class Grudge { public int Against, Event, Town = -1; public Motive Motive; }

    public sealed class Realm
    {
        public int Id, People, House, Capital, Founded, Fell = -1, Ruler = -1, Color, Faith, Truce, Returns;
        public string Root;
        public readonly List<int> Rulers = new List<int>();
        public readonly List<Grudge> Grudges = new List<Grudge>();
        /// <summary> Who crowned it, who took the throne last and what brought it down </summary>
        public int Born = -1, Change = -1, End = -1;
        public bool Alive => Fell < 0;
    }

    public sealed class Person
    {
        public int Id, People, House = -1, Born, Died = -1, Father = -1, Mother = -1, Spouse = -1, Realm = -1, Regnal;
        public string Root;
        public bool Female;
        public Trait Traits;
        /// <summary> Each time they wore a crown </summary>
        public readonly List<(int realm, int from, int to)> Reigns = new List<(int, int, int)>();
        public Fate Fate;
        /// <summary> A realm this person thinks is theirs by right, and the event that gave them the idea </summary>
        public int Claim = -1, ClaimFrom = -1, Wed = -1, BornEvent = -1;
        public readonly List<int> Children = new List<int>();
        public bool Alive => Died < 0;
    }

    public sealed class House { public int Id, People, Founder, ArmsSeed; public string Root; }

    public sealed class Faith { public int Id, Born, Prophet = -1, Event = -1, People; public string Root; public int Form; }

    public sealed class Thing
    {
        public int Id, Made, People, Origin = -1;
        public ThingKind Kind;
        public string Root;
        /// <summary> Who has had it, in order: each one from a year until the next begins </summary>
        public readonly List<(int year, Holder holder, int id, int ev)> Owners = new List<(int, Holder, int, int)>();
        public (int year, Holder holder, int id, int ev) Now => Owners[Owners.Count - 1];
    }

    /// <summary> A long river, named by the people that first lived by it </summary>
    public sealed class Stream { public int People; public string Root; public List<int> Nodes; public float Length; }

    public sealed class Road { public int Id, A, B, Built; public List<int> Nodes; public float Trade; public bool Sea; }

    /// <summary> How the world stood at the end of a year </summary>
    public sealed class Frame
    {
        public short[] Owner;
        public int[] Pop;
        public byte[] Faith;
        public int Total, Births, Deaths, Realms, Towns, Events;
    }
}
