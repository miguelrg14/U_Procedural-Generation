// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcGen.Patterns.Tests
{
    public class PatternsTests
    {
        static Reaction Grown(float feed, float kill, float lean = 0f, int size = 96, int steps = 5000) { var r = new Reaction(size) { Feed = feed, Kill = kill, Lean = lean }; r.Seed(1, 14); for (int i = 0; i < steps; i++) r.Step(); return r; }
        static List<int> Blobs(Reaction r) => Pieces.Sizes(i => r.B[i] > 0.2f, r.Size);

        [Test]
        public void TheSameTwoSubstancesGiveSpotsOrStripesOrNothing()
        {
            var spots = Blobs(Grown(0.03f, 0.0615f)); Assert.Greater(spots.Count, 20); Assert.Less(spots.Max(), 120); var maze = Blobs(Grown(0.029f, 0.057f)); Assert.Less(maze.Count, 5); Assert.Greater(maze.Max(), 2500); Assert.AreEqual(0, Blobs(Grown(0.03f, 0.075f)).Count);
        }

        [Test]
        public void LeaningTurnsTheStripes()
        {
            // Along a stripe there are fewer changes than across it
            float Ratio(float lean) { var r = Grown(0.042f, 0.0605f, lean); int n = r.Size, side = 0, up = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { bool on = r.B[y * n + x] > 0.2f; if (on != r.B[y * n + (x + 1) % n] > 0.2f) side++; if (on != r.B[(y + 1) % n * n + x] > 0.2f) up++; } return side / (float)Math.Max(1, up); }
            Assert.Greater(Ratio(-0.35f), 3f); Assert.Less(Ratio(0.35f), 1f / 3f);
        }

        [Test]
        public void TheMapHoldsWhatIsOnThePots()
        {
            foreach (var (feed, kill) in new[] { (0.0545f, 0.062f), (0.03f, 0.0615f), (0.029f, 0.057f), (0.039f, 0.058f), (0.078f, 0.061f), (0.098f, 0.0555f) }) { float best = 1f; for (int y = 0; y <= 100; y++) for (int x = 0; x <= 100; x++) { var (f, k) = Reaction.OnMap(x / 100f, y / 100f); best = Math.Min(best, Math.Abs(f - feed) + Math.Abs(k - kill)); } Assert.Less(best, 0.001f); }
            Assert.AreEqual(0, Blobs(Grown(Reaction.OnMap(1f, 0.7f).feed, Reaction.OnMap(1f, 0.7f).kill)).Count); Assert.Greater(Blobs(Grown(Reaction.OnMap(0f, 0.7f).feed, Reaction.OnMap(0f, 0.7f).kill)).Max(), 5000);
        }

        [Test]
        public void WithoutTheEaterNothingChanges() { var r = new Reaction(32); for (int i = 0; i < 100; i++) r.Step(); foreach (float a in r.A) Assert.AreEqual(1f, a, 1e-5f); }

        [Test]
        public void TheWorldGoesRound()
        {
            // The same drops moved to a side give the same pattern moved to a side, so there is no seam on the pot
            const int n = 48; var a = new Reaction(n); var b = new Reaction(n); a.Drop(10, 10, 4); b.Drop(10 + 30, 10 + 41, 4); for (int i = 0; i < 600; i++) { a.Step(); b.Step(); } for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) Assert.AreEqual(a.B[y * n + x], b.B[(y + 41) % n * n + (x + 30) % n], 1e-3f);
            var rule = Rule.Random(6); var c = new Rings(n, rule); c.Seed(3); var d = new Rings(n, rule); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) d.Alive[(y + 41) % n * n + (x + 30) % n] = c.Alive[y * n + x]; for (int i = 0; i < 20; i++) { c.Step(); d.Step(); } for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) Assert.AreEqual(c.Alive[y * n + x], d.Alive[(y + 41) % n * n + (x + 30) % n]);
        }

        [Test]
        public void TheHuntKeepsRulesThatMakeShapes()
        {
            int tried = 0, kept = 0; for (int s = 1; kept < 9; s++) { tried++; var r = Rule.Random(s); if (!Hunt.Good(r)) continue; kept++; var c = new Rings(72, r); c.Seed(9); for (int i = 0; i < 50; i++) c.Step(); Assert.That(c.Density, Is.InRange(0.05f, 0.9f), $"rule {s}"); Assert.Less(c.Noise, 0.62f, $"rule {s}"); }
            Debug.Log($"9 rules out of {tried}"); Assert.Greater(tried, 18, "most rules die or fill everything");
        }

        [Test]
        public void SlimeGathersIntoVeins()
        {
            var h = new Habit { Look = 14f, Angle = 0.8f, Turn = 0.35f, Speed = 1f, Fade = 0.04f, Spread = 0.6f, Kinds = 1 }; var s = new Slime(128, 3000, h, 1); for (int i = 0; i < 5; i++) s.Step(); float early = s.Gathered; for (int i = 0; i < 500; i++) s.Step(); Debug.Log($"on the busiest tenth: {early:P0} at first, {s.Gathered:P0} later"); Assert.Greater(s.Gathered, early * 1.5f);
        }

        [Test]
        public void RivalsKeepApart()
        {
            float Shared(float rivals) { var s = new Slime(128, 4000, new Habit { Look = 9f, Angle = 0.6f, Turn = 0.4f, Speed = 1f, Fade = 0.06f, Spread = 0.6f, Rivals = rivals, Kinds = 2 }, 2); for (int i = 0; i < 500; i++) s.Step(); double both = 0, all = 0; for (int i = 0; i < 128 * 128; i++) { both += Math.Min(s.Trail[0][i], s.Trail[1][i]); all += Math.Max(s.Trail[0][i], s.Trail[1][i]); } return (float)(both / all); }
            float apart = Shared(1f), mixed = Shared(-1f); Debug.Log($"ground shared: {apart:P0} when they shun each other, {mixed:P0} when they do not"); Assert.Less(apart, 0.15f); Assert.Greater(mixed, apart * 3f);
        }

        [Test]
        public void PotsAreWholeAndTheMouseFindsThem()
        {
            var points = new List<(float x, float y, float z)>(); var uv = new List<(float u, float v)>(); var extra = new List<(float inside, float height)>(); var tris = new List<int>();
            for (int seed = 0; seed < 30; seed++)
            {
                var p = new Pot(seed); for (int i = 1; i < Pot.Levels; i++) { Assert.Greater(p.Radius[i], 0.1f); Assert.Greater(p.Along[i], p.Along[i - 1]); } p.Build(points, uv, extra, tris); Assert.IsTrue(tris.All(t => t < points.Count)); Assert.AreEqual(points.Count, uv.Count); for (int i = 0; i < points.Count; i += 97) { Assert.AreEqual(points[i].x, points[i + 96].x, 1e-3f); Assert.AreEqual(uv[i].v, uv[i + 96].v); Assert.AreEqual(1f, uv[i + 96].u - uv[i].u, 1e-5f); }
                for (int k = 1; k < 9; k++) { float y = p.Height * k / 10f; Assert.IsTrue(p.Hit(0f, y, -6f, 0f, 0f, 1f, out float hy, out float a)); Assert.AreEqual(y, hy, 0.01f); Assert.AreEqual(-Mathf.PI / 2f, a, 0.02f); Assert.IsFalse(p.Hit(2f, y, -6f, 0f, 0f, 1f, out _, out _)); }
                float was = p.RadiusAt(p.Height * 0.5f); p.Push(p.Height * 0.5f, 0.1f); Assert.Greater(p.RadiusAt(p.Height * 0.5f), was + 0.05f);
            }
        }

        // ───────────────────────────── The graphics card against the reference ─────────────────────────────

        static void NeedsCard() { if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("There is no graphics card here"); }

        [Test]
        public void TheCardGrowsTheSameReaction()
        {
            NeedsCard(); var g = new Grower(); try { g.Set(0.042f, 0.0605f, -0.35f); g.Begin(Kind.Reaction, 64, 1); g.Grow(400); var r = new Reaction(64) { Feed = 0.042f, Kill = 0.0605f, Lean = -0.35f }; r.Seed(1, 64 * 64 / 700); for (int i = 0; i < 400; i++) r.Step(); var c = g.Read(); float worst = 0f; for (int i = 0; i < c.Length; i++) worst = Math.Max(worst, Math.Abs(c[i].g - r.B[i])); Debug.Log($"worst difference {worst}"); Assert.Less(worst, 0.01f); Assert.Greater(r.B.Max(), 0.2f); } finally { g.Dispose(); }
        }

        [Test]
        public void TheCardFollowsTheSameRules()
        {
            NeedsCard(); foreach (int s in new[] { 6, 21, 763, 1994 }) { var rule = Rule.Random(s); var g = new Grower(); try { g.Set(rule); g.Begin(Kind.Rings, 64, 2, rule); g.Grow(12); var r = new Rings(64, rule); r.Seed(2); for (int i = 0; i < 12; i++) r.Step(); var c = g.Read(); int wrong = 0; for (int i = 0; i < c.Length; i++) if (c[i].r > 0.5f != r.Alive[i]) wrong++; Assert.AreEqual(0, wrong, $"rule {s}"); } finally { g.Dispose(); } }
        }

        [Test]
        public void NoWalkerIsLostOnTheCard()
        {
            NeedsCard(); var g = new Grower(); try { g.Set(new Habit { Look = 9f, Angle = 0.6f, Turn = 0.4f, Speed = 1f, Fade = 0f, Spread = 0f, Kinds = 1 }); g.Begin(Kind.Slime, 128, 1); g.Grow(3); float sum = g.Read().Sum(c => c.r); Assert.AreEqual(3f * 65536f, sum, 200f); } finally { g.Dispose(); }
        }
    }
}
