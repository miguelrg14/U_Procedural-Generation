// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.City
{
    public enum CityStyle
    {
        /// <summary> Several grids that meet at odd angles, as when villages grow into each other </summary>
        Patchwork,

        /// <summary> Rings and spokes around an old centre </summary>
        Radial,

        /// <summary> One grid, drawn before anyone lived there </summary>
        Grid,
    }

    [Serializable]
    public struct CitySettings
    {
        public int Seed;
        public CityStyle Style;
        public float Radius, AvenueSpacing, StreetSpacing, Twist, Height;
        public bool River;

        public static CitySettings Default => new CitySettings
        {
            Seed = 1, Style = CityStyle.Patchwork, Radius = 620, AvenueSpacing = 190, StreetSpacing = 62, Twist = 0.18f, Height = 1f, River = true,
        };
    }

    public enum BuildingKind : byte { House, Block, Tower }

    public struct Building
    {
        public Plot Base;
        public BuildingKind Kind;
        public int Floors, Seed;
    }

    /// <summary> Field, streets, blocks, plots and buildings, in that order, each made only from the one before </summary>
    public sealed class CityPlan
    {
        public readonly CitySettings Settings;
        public readonly StreetField Field;
        public readonly StreetGraph Streets;
        public readonly List<Plot> Blocks = new List<Plot>(), Water = new List<Plot>(), Parks = new List<Plot>();

        /// <summary> Pavements and what is inside them: convex pieces of block, up to the kerb </summary>
        public readonly List<(Plot plot, bool green)> Ground = new List<(Plot, bool)>();
        public readonly List<Building> Buildings = new List<Building>();
        public readonly List<Vector2> Trees = new List<Vector2>();
        public readonly List<Vector2> Centers = new List<Vector2>();
        /// <summary> The river between its quays and its bridges </summary>
        public readonly List<Plot> OpenWater = new List<Plot>();
        public int Plots { get; private set; }

        public const float Pavement = 2.4f;

        public static float HalfWidth(int road) => road switch
        {
            (int)Road.Avenue => 9f,
            (int)Road.Ring => 8f,
            (int)Road.Quay => 5.5f,
            (int)Road.Street => 4.2f,
            _ => 0f,
        };

        public CityPlan(CitySettings settings)
        {
            Settings = settings;
            var random = new System.Random(settings.Seed);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            float r = settings.Radius, turn = Next(0, Mathf.PI / 2);
            Field = new StreetField(settings.Style == CityStyle.Grid ? 0.02f : settings.Twist, settings.Seed);
            Centers.Add(new Vector2(Next(-0.12f, 0.12f), Next(-0.12f, 0.12f)) * r);
            switch (settings.Style)
            {
                case CityStyle.Grid:
                    Field.AddGrid(Vector2.zero, turn, r * 10);
                    break;
                case CityStyle.Radial:
                    Field.AddRadial(Centers[0], r * 0.75f, 1.4f);
                    Field.AddGrid(Vector2.zero, turn, r * 10, 0.12f);
                    break;
                default:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2 / 5 + Next(-0.4f, 0.4f);
                        Field.AddGrid(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r * 0.62f), Next(0, Mathf.PI / 2), r * 0.42f);
                    }
                    Field.AddRadial(Centers[0], r * 0.3f, 1.2f);
                    break;
            }
            Centers.Add(Rotate(new Vector2(Next(0.4f, 0.6f) * r, 0), Next(0, Mathf.PI * 2)));
            if (settings.River)
                Field.River = new River(Next(0, Mathf.PI), Next(0.12f, 0.3f) * r * (random.Next(2) * 2 - 1), Next(40, 90), Next(130, 220), Next(0, 6), Next(50, 75));

            var tracer = new Tracer(Field, r, settings.Seed);
            tracer.Fill(Road.Avenue, settings.AvenueSpacing);
            tracer.Fill(Road.Street, settings.StreetSpacing);
            var ring = new StreetLine { Road = Road.Ring };
            int steps = Mathf.RoundToInt(r * 2 * Mathf.PI / 12);
            for (int i = 0; i <= steps; i++) ring.Points.Add(Rotate(new Vector2(r - 4, 0), i * 2 * Mathf.PI / steps));
            tracer.Lines.Add(ring);
            if (Field.River != null)
                for (int side = -1; side <= 1; side += 2)
                {
                    var bank = new StreetLine { Road = Road.Quay };
                    for (float u = -r * 1.3f; u <= r * 1.3f; u += 9)
                    {
                        var p = Field.River.Bank(u, side);
                        if (p.magnitude < r + 6) bank.Points.Add(p);
                    }
                    if (bank.Points.Count > 2) tracer.Lines.Add(bank);
                }
            Streets = StreetGraph.From(tracer.Lines);
            foreach (var block in Streets.Blocks()) Build(block, random);
        }

        static Vector2 Rotate(Vector2 v, float a) => new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));

        /// <summary> How much of a centre a place is, from 0 to 1 </summary>
        public float Density(Vector2 p)
        {
            float a = (p - Centers[0]).magnitude / (Settings.Radius * 0.36f), b = (p - Centers[1]).magnitude / (Settings.Radius * 0.2f);
            return Mathf.Clamp01(Mathf.Exp(-a * a) + 0.6f * Mathf.Exp(-b * b));
        }

        void Build(Plot block, System.Random random)
        {
            var center = block.Center;
            if (Field.River != null && Mathf.Abs(Field.River.Distance(center)) < Field.River.Width * 0.45f)
            {
                Water.Add(block);
                var parts = new List<Plot>();
                block.SplitDents(parts);
                foreach (var part in parts)
                    if (part.Inset(HalfWidth) is Plot open) OpenWater.Add(open);
                return;
            }
            Blocks.Add(block);
            float density = Density(center);
            block.Simplify(0.9f);
            bool park = block.Area > 1200 && random.NextDouble() < 0.07;
            if (park) Parks.Add(block);
            var pieces = new List<Plot>();
            block.SplitDents(pieces);
            foreach (var piece in pieces)
            {
                var kerb = piece.Inset(HalfWidth);
                if (kerb == null) continue;
                Ground.Add((kerb, park || density < 0.32f));
                if (park)
                {
                    Plant(kerb, 70, random);
                    continue;
                }
                var plots = new List<Plot>();
                piece.Divide(density > 0.6f ? 1500 : density > 0.25f ? 900 : 420, random, plots);
                foreach (var plot in plots)
                {
                    Plots++;
                    float gap = density > 0.32f ? 0.4f : 1.5f, front = density > 0.32f ? 0.3f : 2f;
                    var ground = plot.Inset(side => side < 0 ? gap : HalfWidth(side) + Pavement + front);
                    if (ground == null) continue;
                    var (_, length, width) = ground.Box();
                    // Too thin for a building, or shut in behind the others: a garden
                    if (!plot.HasRoad || width < 6.5f || ground.Area < 55 || length > width * 6 || Crowds(ground, block))
                    {
                        Plant(ground, 60, random);
                        continue;
                    }
                    var here = ground.Center;
                    float d = Density(here), chance = (float)random.NextDouble();
                    var building = new Building { Base = ground, Seed = random.Next(1 << 16) };
                    if (d > 0.5f && ground.Area > 260 && width > 14)
                    {
                        building.Kind = BuildingKind.Tower;
                        building.Floors = 6 + (int)((8 + 40 * chance * chance) * d * Settings.Height);
                    }
                    else if (d > 0.14f)
                    {
                        building.Kind = BuildingKind.Block;
                        building.Floors = 2 + (int)((2 + 6 * d + 2 * chance) * Settings.Height);
                    }
                    else
                    {
                        building.Kind = BuildingKind.House;
                        building.Floors = 1 + (chance > 0.35f ? 1 : 0);
                        if (random.Next(3) > 0) Plant(plot.Inset(side => side < 0 ? 1.4f : HalfWidth(side) + Pavement + 0.8f), 130, random, ground);
                    }
                    Buildings.Add(building);
                }
            }
        }

        /// <summary>
        ///     Too close to a street its own plot does not front. At a corner that pokes into the block two cuts may meet,
        ///     and the plot between them knows nothing of the streets on the other side of each
        /// </summary>
        static bool Crowds(Plot plot, Plot block)
        {
            for (int i = 0; i < block.Points.Count; i++)
            {
                Vector2 a = block.Points[i], b = block.Points[(i + 1) % block.Points.Count];
                float least = HalfWidth(block.Sides[i]) + 0.5f;
                for (int k = 0; k < plot.Points.Count; k++)
                {
                    Vector2 c = plot.Points[k], d = plot.Points[(k + 1) % plot.Points.Count];
                    if (Apart(c, a, b) < least || Apart(a, c, d) < least) return true;
                }
            }
            return false;
        }

        static float Apart(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            return (a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)) - p).magnitude;
        }

        /// <summary> Trees about one every so many square metres, none of them inside the building </summary>
        void Plant(Plot plot, float each, System.Random random, Plot not = null)
        {
            if (plot == null) return;
            var (way, length, width) = plot.Box();
            var across = new Vector2(-way.y, way.x);
            var center = plot.Center;
            for (int i = (int)(plot.Area / each); i > 0; i--)
            {
                var p = center + way * (((float)random.NextDouble() - 0.5f) * length) + across * (((float)random.NextDouble() - 0.5f) * width);
                if (Holds(plot, p, 1f) && (not == null || !Holds(not, p, -1.6f))) Trees.Add(p);
            }
        }

        /// <summary> Whether a point is inside a convex plot, at least so far from its sides </summary>
        public static bool Holds(Plot plot, Vector2 p, float margin)
        {
            for (int i = 0; i < plot.Points.Count; i++)
            {
                Vector2 a = plot.Points[i], way = (plot.Points[(i + 1) % plot.Points.Count] - a).normalized;
                if (way.x * (p.y - a.y) - way.y * (p.x - a.x) < margin) return false;
            }
            return true;
        }
    }
}
