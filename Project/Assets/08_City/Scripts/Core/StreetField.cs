// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.City
{
    /// <summary> A river that winds across the city </summary>
    public sealed class River
    {
        public readonly float Width;
        readonly Vector2 along, across;
        readonly float offset, sway, length, phase;

        public River(float angle, float offset, float sway, float length, float phase, float width)
        {
            along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            across = new Vector2(-along.y, along.x);
            this.offset = offset;
            this.sway = sway;
            this.length = length;
            this.phase = phase;
            Width = width;
        }

        float Middle(float u) => offset + sway * Mathf.Sin(u / length + phase);
        float Slope(float u) => sway / length * Mathf.Cos(u / length + phase);

        /// <summary> Distance to the middle of the river, with sign </summary>
        public float Distance(Vector2 p)
        {
            float u = Vector2.Dot(p, along), slope = Slope(u);
            return (Vector2.Dot(p, across) - Middle(u)) / Mathf.Sqrt(1 + slope * slope);
        }

        public bool Contains(Vector2 p) => Mathf.Abs(Distance(p)) < Width / 2;

        public float Angle(Vector2 p) => Mathf.Atan2(along.y, along.x) + Mathf.Atan(Slope(Vector2.Dot(p, along)));

        /// <summary> A point of the bank on one side (-1 or 1) </summary>
        public Vector2 Bank(float u, float side)
        {
            float slope = Slope(u), k = 1 / Mathf.Sqrt(1 + slope * slope);
            var normal = (across - along * slope) * k;
            return along * u + across * Middle(u) + normal * (side * Width / 2);
        }
    }

    /// <summary>
    ///     Which way streets run at each point. A street has a direction but no sense (a wall facing north and one facing
    ///     south are the same street), so directions are added up as doubled angles: 0° and 180° reinforce each other
    ///     instead of cancelling out, which plain vectors would do. It is a tensor field in all but name.
    /// </summary>
    public sealed class StreetField
    {
        struct Source
        {
            public Vector2 Center;
            public float Angle, Reach, Weight;
            public bool Radial;
        }

        readonly List<Source> sources = new List<Source>();
        readonly float twist;
        readonly Vector2 shift;
        public River River;

        public StreetField(float twist, int seed)
        {
            this.twist = twist;
            var random = new System.Random(seed);
            shift = new Vector2((float)random.NextDouble() * 500, (float)random.NextDouble() * 500);
        }

        /// <summary> Streets in a grid turned by an angle, strongest at the centre and fading with distance </summary>
        public void AddGrid(Vector2 center, float angle, float reach, float weight = 1) =>
            sources.Add(new Source { Center = center, Angle = angle, Reach = reach, Weight = weight });

        /// <summary> Streets in rings and spokes around a point </summary>
        public void AddRadial(Vector2 center, float reach, float weight = 1) =>
            sources.Add(new Source { Center = center, Reach = reach, Weight = weight, Radial = true });

        /// <summary> Direction of the main family of streets at a point; the other family is at right angles </summary>
        public Vector2 Direction(Vector2 p)
        {
            float x = 0, y = 0;
            foreach (var s in sources)
            {
                var d = p - s.Center;
                float angle = s.Radial ? Mathf.Atan2(d.y, d.x) + Mathf.PI / 2 : s.Angle;
                float w = s.Weight * Mathf.Exp(-d.sqrMagnitude / (s.Reach * s.Reach));
                // Right on the centre of the rings there is no direction to follow
                if (s.Radial) w *= Mathf.Clamp01(d.magnitude / 20f);
                x += w * Mathf.Cos(2 * angle);
                y += w * Mathf.Sin(2 * angle);
            }
            if (River != null)
            {
                float d = River.Distance(p) / (River.Width * 1.6f), w = 1.6f * Mathf.Exp(-d * d), angle = River.Angle(p);
                x += w * Mathf.Cos(2 * angle);
                y += w * Mathf.Sin(2 * angle);
            }
            float half = Mathf.Atan2(y, x) / 2;
            if (twist > 0) half += twist * 0.5f * (Mathf.Sin(p.x / 120f + p.y / 210f + shift.x) + Mathf.Sin(p.y / 105f - p.x / 260f + shift.y));
            return new Vector2(Mathf.Cos(half), Mathf.Sin(half));
        }
    }
}
