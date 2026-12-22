// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.City
{
    /// <summary> Cars that wander the streets, keeping to the right, slowing down at corners and for the car ahead </summary>
    public sealed class Traffic
    {
        public struct Car
        {
            public int From, To;
            public float Along, Speed;
            public Vector2 Position, Way;
        }

        public readonly Car[] Cars;
        readonly StreetGraph streets;
        readonly System.Random random;
        readonly Dictionary<(int, int), List<int>> onRoad = new Dictionary<(int, int), List<int>>();

        public Traffic(StreetGraph streets, int count, int seed)
        {
            this.streets = streets;
            random = new System.Random(seed);
            var places = new List<(int, int, float)>();
            float total = 0;
            for (int a = 0; a < streets.Nodes.Count; a++)
                foreach (var (b, road) in streets.Links[a])
                {
                    // Avenues carry more
                    total += (streets.Nodes[a] - streets.Nodes[b]).magnitude * (road == Road.Street ? 1 : 3);
                    places.Add((a, b, total));
                }
            Cars = new Car[places.Count == 0 ? 0 : count];
            for (int i = 0; i < Cars.Length; i++)
            {
                float pick = (float)random.NextDouble() * total;
                int low = 0, high = places.Count - 1;
                while (low < high)
                {
                    int middle = (low + high) / 2;
                    if (places[middle].Item3 < pick) low = middle + 1;
                    else high = middle;
                }
                var (a, b, _) = places[low];
                float length = (streets.Nodes[a] - streets.Nodes[b]).magnitude;
                Cars[i] = new Car { From = a, To = b, Along = (float)random.NextDouble() * length, Speed = 6 };
                Enter(i, a, b);
                Place(ref Cars[i], length, 1);
            }
        }

        void Enter(int car, int a, int b)
        {
            if (!onRoad.TryGetValue((a, b), out var list)) onRoad[(a, b)] = list = new List<int>();
            list.Add(car);
        }

        Road Kind(int a, int b)
        {
            foreach (var (n, road) in streets.Links[a])
                if (n == b) return road;
            return Road.Street;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Cars.Length; i++)
            {
                ref var car = ref Cars[i];
                float length = (streets.Nodes[car.To] - streets.Nodes[car.From]).magnitude, left = length - car.Along;
                float limit = Kind(car.From, car.To) == Road.Street ? 9f : 15f;
                // A bend in the same street is no corner
                if (streets.Links[car.To].Count > 2) limit = Mathf.Min(limit, 4f + left * 0.35f);
                foreach (int other in onRoad[(car.From, car.To)])
                {
                    float gap = Cars[other].Along - car.Along;
                    if (other != i && (gap > 0 || gap == 0 && other > i)) limit = Mathf.Min(limit, Mathf.Max(0, gap - 6f) * 0.8f);
                }
                car.Speed = Mathf.MoveTowards(car.Speed, limit, dt * (limit < car.Speed ? 9f : 3.5f));
                car.Along += car.Speed * dt;
                if (car.Along >= length)
                {
                    onRoad[(car.From, car.To)].Remove(i);
                    int next = Choose(car.From, car.To);
                    car.Along -= length;
                    car.From = car.To;
                    car.To = next;
                    Enter(i, car.From, car.To);
                    length = (streets.Nodes[car.To] - streets.Nodes[car.From]).magnitude;
                    car.Along = Mathf.Min(car.Along, length);
                }
                Place(ref car, length, 1 - Mathf.Exp(-6 * dt));
            }
        }

        /// <summary> Anywhere but back, straight on more often than not </summary>
        int Choose(int from, int at)
        {
            var links = streets.Links[at];
            Vector2 p = streets.Nodes[at], way = (p - streets.Nodes[from]).normalized;
            float total = 0;
            int chosen = from;
            foreach (var (n, road) in links)
            {
                if (n == from) continue;
                float weight = (1.15f + Vector2.Dot((streets.Nodes[n] - p).normalized, way)) * (road == Road.Street ? 1 : 2);
                total += weight;
                if (random.NextDouble() * total < weight) chosen = n;
            }
            return chosen;
        }

        void Place(ref Car car, float length, float turn)
        {
            Vector2 a = streets.Nodes[car.From], way = (streets.Nodes[car.To] - a) / Mathf.Max(1e-3f, length);
            float lane = CityPlan.HalfWidth((int)Kind(car.From, car.To)) * 0.45f;
            var at = a + way * car.Along + new Vector2(way.y, -way.x) * lane;
            // It eases into its new lane and direction rather than jumping to them at the corner
            car.Position = turn >= 1 || (car.Position - at).sqrMagnitude > 400 ? at : Vector2.Lerp(car.Position, at, Mathf.Max(turn, 0.12f));
            car.Way = turn >= 1 ? way : (Vector2.Lerp(car.Way, way, turn) + way * 0.001f).normalized;
        }
    }
}
