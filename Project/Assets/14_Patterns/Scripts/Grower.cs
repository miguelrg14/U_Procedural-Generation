// Miguel Rodríguez Gallego
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcGen.Patterns
{
    public enum Kind { Reaction, Rings, Slime }

    /// <summary> Any of the three growers on the graphics card: each step is a picture painted from the one before </summary>
    public sealed class Grower : IDisposable
    {
        const int Side = 256; // walkers of the slime, by the side of their picture

        public Kind Kind { get; private set; } public int Size { get; private set; } public int Steps { get; private set; } public RenderTexture Cover { get; private set; } public bool Map;
        readonly Material stuff; RenderTexture now, next, walkers, walked; Mesh dots; CommandBuffer drop; float clock;

        public Grower() { stuff = new Material(Resources.Load<Shader>("Patterns-Grow")) { hideFlags = HideFlags.HideAndDontSave }; drop = new CommandBuffer { name = "Trails" }; }

        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
        static RenderTexture Make(int size, bool exact, bool smooth = false)
        {
            var format = exact && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat) ? RenderTextureFormat.ARGBFloat : RenderTextureFormat.ARGBHalf;
            var t = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear) { filterMode = smooth ? FilterMode.Trilinear : FilterMode.Point, wrapMode = TextureWrapMode.Repeat, useMipMap = smooth, autoGenerateMips = smooth, anisoLevel = smooth ? 4 : 0, hideFlags = HideFlags.HideAndDontSave }; t.Create(); return t;
        }

        static void Drop(ref RenderTexture t) { if (t != null) { t.Release(); Kill(t); } t = null; }
        void Clear() { Drop(ref now); Drop(ref next); Drop(ref walkers); Drop(ref walked); var c = Cover; Drop(ref c); Cover = null; }
        public void Dispose() { Clear(); drop.Release(); if (dots != null) Kill(dots); Kill(stuff); }

        public void Begin(Kind kind, int size, int seed, Rule rule = null)
        {
            Clear(); Kind = kind; Size = size; Steps = 0; clock = seed * 7.13f % 911f; now = Make(size, kind != Kind.Slime); next = Make(size, kind != Kind.Slime); Cover = Make(size, false, true); stuff.SetFloat("_Size", size); stuff.SetFloat("_BrushKind", (float)kind);
            if (kind == Kind.Slime)
            {
                walkers = Make(Side, true); walked = Make(Side, true); Active(null); stuff.SetFloat("_Side", Side); stuff.SetFloat("_Born", 1f); stuff.SetFloat("_Clock", clock); Graphics.Blit(Texture2D.blackTexture, walkers, stuff, 2); stuff.SetFloat("_Born", 0f);
                var was = RenderTexture.active; RenderTexture.active = now; GL.Clear(false, true, Color.clear); RenderTexture.active = was;
                if (dots == null) { var p = new Vector3[Side * Side]; var k = new int[p.Length]; for (int i = 0; i < p.Length; i++) { p[i] = new Vector3((i % Side + 0.5f) / Side, (i / Side + 0.5f) / Side); k[i] = i; } dots = new Mesh { indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave }; dots.SetVertices(p); dots.SetIndices(k, MeshTopology.Points, 0); }
                return;
            }
            // The first moment is the same that the reference in C# starts from
            var data = new Vector4[size * size];
            if (kind == Kind.Reaction) { var r = new Reaction(size); if (Map) for (int y = 6; y < size; y += 13) for (int x = 6 + y % 2 * 5; x < size; x += 13) r.Drop(x, y, 3); else r.Seed(seed, size * size / 700); for (int i = 0; i < data.Length; i++) data[i] = new Vector4(r.A[i], r.B[i], 0f, 1f); }
            else { var r = new Rings(size, rule); r.Seed(seed); for (int i = 0; i < data.Length; i++) { float v = r.Alive[i] ? 1f : 0f; data[i] = new Vector4(v, v * 0.5f, 0f, 1f); } }
            Load(data);
        }

        void Active(RenderTexture t) => RenderTexture.active = t;
        void Load(Vector4[] data) { var t = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave }; t.SetPixelData(data, 0); t.Apply(false); Graphics.Blit(t, now); UnityEngine.Object.DestroyImmediate(t); }

        public void Set(float feed, float kill, float lean) { stuff.SetFloat("_Feed", feed); stuff.SetFloat("_Kill", kill); stuff.SetFloat("_Lean", lean); }

        public void Set(Rule rule)
        {
            var b = new Vector4[Rule.MostBands]; for (int i = 0; i < rule.Bands.Count && i < b.Length; i++) { var q = rule.Bands[i]; b[i] = new Vector4(q.Outer ? 1f : 0f, q.Low, q.High, q.Lives ? 1f : 0f); }
            stuff.SetVectorArray("_Bands", b); stuff.SetFloat("_BandCount", rule.Bands.Count - 0.5f); stuff.SetVector("_Reach", new Vector4(rule.Inner, rule.From, rule.To));
        }

        public void Set(Habit h) { stuff.SetVector("_Look", new Vector4(h.Look, h.Angle, h.Turn, h.Speed)); stuff.SetFloat("_Fade", h.Fade); stuff.SetFloat("_Spread", h.Spread); stuff.SetFloat("_Rivals", h.Rivals); stuff.SetFloat("_Kinds", h.Kinds); }

        public void Grow(int steps)
        {
            stuff.SetFloat("_Map", Map ? 1f : 0f);
            for (int k = 0; k < steps; k++)
            {
                Steps++; clock = (clock + 1f) % 911f; stuff.SetFloat("_Clock", clock);
                if (Kind == Kind.Slime)
                {
                    stuff.SetTexture("_Trail", now); Graphics.Blit(walkers, walked, stuff, 2); (walkers, walked) = (walked, walkers);
                    drop.Clear(); drop.SetGlobalTexture("_MainTex", walkers); drop.SetRenderTarget(now); block ??= new MaterialPropertyBlock(); block.SetTexture("_MainTex", walkers); drop.DrawMesh(dots, Matrix4x4.identity, stuff, 0, 3, block); Graphics.ExecuteCommandBuffer(drop); Turn(4);
                }
                else Turn(Kind == Kind.Reaction ? 0 : 1);
            }
        }
        MaterialPropertyBlock block;

        void Turn(int pass) { Graphics.Blit(now, next, stuff, pass); (now, next) = (next, now); }
        public void Paint(Vector2 uv, float radius, bool on) { stuff.SetVector("_Brush", new Vector4(uv.x - Mathf.Floor(uv.x), uv.y - Mathf.Floor(uv.y), radius, on ? 1f : 0f)); stuff.SetFloat("_Clock", clock); Turn(5); }
        public void Show() => Graphics.Blit(now, Cover, stuff, 6);

        /// <summary> A copy of what is on the pot now, that will not change any more </summary>
        public RenderTexture Keep() { Show(); var t = Make(Size, false, true); Graphics.Blit(Cover, t); return t; }

        /// <summary> The raw numbers, for the tests </summary>
        public Color[] Read() { var t = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true); var was = RenderTexture.active; RenderTexture.active = now; t.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); RenderTexture.active = was; var p = t.GetPixels(); UnityEngine.Object.DestroyImmediate(t); return p; }
    }
}
