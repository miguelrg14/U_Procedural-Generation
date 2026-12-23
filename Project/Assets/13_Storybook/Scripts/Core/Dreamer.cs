// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Storybook
{
    /// <summary> A hamlet, drawn step by step with the same tools the player has </summary>
    public static class Dreamer
    {
        public static List<Action<Plan>> Hamlet(int seed)
        {
            var random = new System.Random(seed * 131 + 7); var steps = new List<Action<Plan>>();
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            float turn = R(-25f, 25f); Vector2 x = new Vector2(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad)), z = new Vector2(-x.y, x.x);
            Vector2 P(float a, float b) => x * a + z * b;
            int color = random.Next(6); float w = R(3.2f, 4.2f), d = R(2f, 2.4f), side = random.Next(2) == 0 ? 1f : -1f;
            var taken = new List<Body>();
            void Raise(Body b) { taken.Add(b); steps.Add(p => p.Add(Copy(b))); }
            // A big house with a wing and a tower at its corner
            Raise(new Body { At = P(0f, 3f), Wide = w, Deep = d, Turn = turn, Tall = R(4.9f, 5.4f), Color = color });
            Raise(new Body { At = P(side * (w - 1.6f), 0.6f), Wide = 1.7f, Deep = 2.8f, Turn = turn, Tall = R(2.6f, 5f), Color = color });
            Raise(new Body { Round = true, At = P(-side * (w + 0.1f), 1.5f), Wide = R(1.35f, 1.7f), Turn = turn, Tall = R(7.2f, 8.6f), Color = color + 1, Finish = Finish.Stone });
            // The wall round the yard, from the tower to a second one, battlements and all
            var far = P(side * R(8.5f, 10f), -R(6f, 7.5f));
            var wall = new Line { Tall = R(2f, 2.7f), Points = { P(-side * (w + 0.1f), 1.5f), P(-side * 8.6f, -2.2f), P(-side * 7.2f, -7.4f), P(0f, -9f), far } };
            steps.Add(p => p.Add(new Line { Tall = wall.Tall, Points = new List<Vector2>(wall.Points) }));
            Raise(new Body { Round = true, At = far, Wide = R(1.3f, 1.6f), Tall = R(4.4f, 5.6f), Roof = random.Next(2) == 0 ? Roof.Battlements : Roof.Tiles, Finish = Finish.Stone, Color = color + 2 });
            // A path from the door through the wall and away
            float bend = R(-2.5f, 2.5f); var main = new Line { Path = true, Points = { P(-side * 1.2f, 0.6f), P(-side * 1f, -3f), P(bend, -7f), P(bend * 0.6f, -12f), P(bend + 4f, -17f), P(bend + 5f, -24f) } };
            steps.Add(p => p.Add(new Line { Path = true, Points = new List<Vector2>(main.Points) }));
            // Cottages beside it, each with its own way to the door
            for (int k = 0, tries = 0; k < 4 && tries < 200; tries++)
            {
                var at = P(R(-20f, 20f), R(-20f, 16f)); var c = new Body { At = at, Wide = R(1.7f, 2.5f), Deep = R(1.4f, 1.8f), Turn = turn + R(-40f, 40f), Tall = R(2.5f, 2.9f), Color = random.Next(6), Finish = random.Next(4) == 0 ? Finish.Stone : Finish.Plaster };
                bool free = at.magnitude < 21f && main.Distance(at) > 3.6f && wall.Distance(at) > 4.4f; foreach (var b in taken) free &= (b.At - at).magnitude > b.Reach + c.Reach + 2.2f;
                if (!free) continue;
                k++; Raise(c); var s = main.Smooth; var join = s[0]; foreach (var q in s) if ((q - at).sqrMagnitude < (join - at).sqrMagnitude) join = q;
                var out_ = -c.Z * Mathf.Sign(Vector2.Dot(-c.Z, join - at) + 1e-4f); var way = new Line { Path = true, Points = { at + out_ * (c.Deep + 0.2f), at + out_ * (c.Deep + 2f), Vector2.Lerp(at, join, 0.75f) + P(R(-1f, 1f), R(-1f, 1f)), join } };
                bool clear = true; foreach (var b in taken) if (b != c) foreach (var q in way.Smooth) clear &= b.Distance(q) > 0.4f;
                if (clear) steps.Add(p => p.Add(new Line { Path = true, Points = new List<Vector2>(way.Points) }));
            }
            return steps;
        }

        static Body Copy(Body b) => new Body { Round = b.Round, At = b.At, Wide = b.Wide, Deep = b.Deep, Turn = b.Turn, Tall = b.Tall, Roof = b.Roof, Finish = b.Finish, Color = b.Color };
    }
}
