// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary>
    ///     A family tree around one person: a line of parent and child from two generations up to two down, and beside each
    ///     of the line their brothers and sisters. Only one of each row has children drawn, so no two lines ever cross
    /// </summary>
    public sealed class Family
    {
        public sealed class Box { public int Person = -1, More, Row, Parent = -1; public Rect At; }
        public readonly List<Box> Boxes = new List<Box>();
        public int Rows { get; }

        public Family(History h, int focus, float width, float height, int columns = 5)
        {
            var line = new List<int> { focus };
            for (int up = 0; up < 2; up++)
            {
                int parent = Parent(h, h.Persons[line[0]]);
                if (parent < 0) break;
                line.Insert(0, parent);
            }
            int depth = line.Count - 1;
            // Down: the first child who has children of their own or wore a crown, or else the first
            for (int down = 0; down < 2; down++)
            {
                var children = h.Persons[line[line.Count - 1]].Children;
                if (children.Count == 0) break;
                int at = children.FindIndex(c => h.Persons[c].Children.Count > 0 || h.Persons[c].Reigns.Count > 0);
                line.Add(children[Mathf.Max(0, at)]);
            }
            var rows = new List<List<Box>> { new List<Box> { new Box { Person = line[0] } } };
            var above = rows[0][0];
            int index = 0, count = 1;
            for (int i = 1; i <= depth + 2; i++)
            {
                if (i - 1 >= line.Count) break;
                var parent = h.Persons[line[i - 1]];
                if (parent.Children.Count == 0) break;
                var ids = new List<int>(parent.Children);
                int keep = i < line.Count ? line[i] : -1;
                var row = new List<Box>();
                int hidden = 0;
                if (ids.Count > columns)
                    while (ids.Count > columns - 1)
                    {
                        int drop = ids.Count - 1;
                        if (ids[drop] == keep) drop--;
                        ids.RemoveAt(drop); hidden++;
                    }
                Box next = null; int nextIndex = 0;
                foreach (int id in ids)
                {
                    var box = new Box { Person = id, Row = i, Parent = index };
                    if (id == keep) { next = box; nextIndex = count + row.Count; }
                    row.Add(box);
                }
                if (hidden > 0) row.Add(new Box { More = hidden, Row = i, Parent = index });
                rows.Add(row);
                count += row.Count;
                if (next == null) break;
                above = next; index = nextIndex;
            }
            Rows = rows.Count;
            float step = height / Mathf.Max(3, rows.Count), column = width / columns;
            float w = column - 8f, high = Mathf.Min(step - 16f, width * 0.11f);
            for (int r = 0; r < rows.Count; r++)
            {
                float left = (width - rows[r].Count * column) / 2f;
                for (int k = 0; k < rows[r].Count; k++)
                {
                    var box = rows[r][k];
                    box.At = new Rect(left + k * column + 4f, r * step + (step - high) / 2f, w, high);
                    Boxes.Add(box);
                }
            }
        }

        /// <summary> The parent through whom the house came, or else the one who wore a crown </summary>
        public static int Parent(History h, Person p)
        {
            if (p.Father < 0) return p.Mother;
            if (p.Mother < 0) return p.Father;
            var f = h.Persons[p.Father]; var m = h.Persons[p.Mother];
            if (f.House == p.House && m.House != p.House) return p.Father;
            if (m.House == p.House && f.House != p.House) return p.Mother;
            return m.Reigns.Count > 0 && f.Reigns.Count == 0 ? p.Mother : p.Father;
        }
    }
}
