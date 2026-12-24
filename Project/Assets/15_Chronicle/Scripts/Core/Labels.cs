// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary> Where names may go: nothing is written over what is already there </summary>
    public sealed class Labels
    {
        /// <summary> The names written, and everything that takes up room, names included </summary>
        public readonly List<(string text, Rect box)> Written = new List<(string, Rect)>();
        public readonly List<Rect> Taken = new List<Rect>();
        public Rect Bounds = new Rect(-2f, -2f, 130f, 106f);
        public int LeftOut { get; private set; }

        public void Clear() { Written.Clear(); Taken.Clear(); LeftOut = 0; }
        public void Block(Rect box) => Taken.Add(box);

        public bool Free(Rect box)
        {
            if (box.xMin < Bounds.xMin || box.yMin < Bounds.yMin || box.xMax > Bounds.xMax || box.yMax > Bounds.yMax) return false;
            foreach (var other in Taken) if (other.Overlaps(box)) return false;
            return true;
        }

        /// <summary> Takes the first of the places that is free and says which, or -1 if there is no room </summary>
        public int Place(string text, IReadOnlyList<Rect> places)
        {
            for (int i = 0; i < places.Count; i++)
                if (Free(places[i])) { Taken.Add(places[i]); Written.Add((text, places[i])); return i; }
            LeftOut++;
            return -1;
        }
    }
}
