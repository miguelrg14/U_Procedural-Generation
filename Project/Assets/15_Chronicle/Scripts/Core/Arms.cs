// Miguel Rodríguez Gallego
using UnityEngine;

namespace ProcGen.Chronicle
{
    /// <summary> A coat of arms made by rule from a number: a field, a way of dividing it and a figure, metal never on metal </summary>
    public readonly struct Arms
    {
        static readonly Color[] Metals = { new Color32(214, 170, 58, 255), new Color32(232, 230, 220, 255) };
        static readonly Color[] Paints = { new Color32(158, 42, 36, 255), new Color32(40, 72, 128, 255), new Color32(46, 100, 62, 255), new Color32(46, 40, 40, 255), new Color32(104, 52, 104, 255) };
        public static readonly Color Ink = new Color32(46, 34, 24, 255);

        public readonly Color Field, Second, Charge;
        public readonly int Division, Figure;

        public Arms(int seed)
        {
            var random = new System.Random(seed);
            Field = Paints[random.Next(Paints.Length)];
            Charge = Metals[random.Next(Metals.Length)];
            Division = random.Next(6);
            do Second = Paints[random.Next(Paints.Length)]; while (Second == Field);
            Figure = random.Next(8);
        }

        /// <summary> Inside the shield: x from -0.5 to 0.5 and y from -0.6 to 0.6 </summary>
        public static bool Inside(float x, float y) => Mathf.Abs(x) <= 0.5f && y <= 0.6f && (y >= 0f || x * x / 0.25f + y * y / 0.36f <= 1f);

        public Color At(float x, float y)
        {
            float ax = Mathf.Abs(x), r = Mathf.Sqrt(x * x + y * y);
            bool figure = Figure switch
            {
                0 => r < 0.24f,
                1 => ax < 0.075f && Mathf.Abs(y) < 0.32f || Mathf.Abs(y - 0.06f) < 0.075f && ax < 0.28f,
                2 => r < 0.28f && (x * x + (y - 0.12f) * (y - 0.12f)) > 0.05f, // a crescent
                3 => ax + Mathf.Abs(y) * 0.75f < 0.27f,
                4 => y > -0.28f && y < 0.2f && ax < 0.16f || y >= 0.2f && y < 0.32f && ax < 0.24f && (ax < 0.05f || ax > 0.13f), // a tower
                5 => y < -0.12f && y > -0.3f && ax < 0.05f || y >= -0.12f && y < 0.34f && ax < (0.34f - y) * 0.55f, // a tree
                6 => r < 0.3f * (0.55f + 0.45f * Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(x, y) * 2.5f)), 3f)), // a star
                _ => x * x / 0.09f + y * y / 0.02f < 1f && x < 0.16f || x >= 0.14f && x < 0.3f && Mathf.Abs(y) < (x - 0.14f) * 0.9f, // a fish
            };
            if (figure) return Charge;
            bool other = Division switch { 1 => x > 0f, 2 => y > 0.18f, 3 => x > 0f != y > 0f, 4 => Mathf.Abs(y + ax * 0.8f - 0.12f) < 0.14f, 5 => x + y > 0.02f, _ => false };
            return other ? Second : Field;
        }

        public Texture2D Texture(int width = 40, int height = 48)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    float x = (i + 0.5f) / width - 0.5f, y = ((j + 0.5f) / height - 0.5f) * 1.2f;
                    bool inside = Inside(x * 1.04f, y * 1.04f), core = Inside(x * 1.18f, y * 1.14f);
                    pixels[j * width + i] = !inside ? Color.clear : core ? At(x, y) : Ink;
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
