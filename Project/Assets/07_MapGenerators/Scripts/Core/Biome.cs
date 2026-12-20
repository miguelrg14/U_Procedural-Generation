// Miguel Rodríguez Gallego
namespace ProcGen.MapGenerators
{
    /// <summary> Kinds of ground of the noise and cave maps, ordered by height </summary>
    public enum Biome { Water, Sand, Grass, Forest, Mountain }

    public static class Biomes
    {
        public const int Count = 5;
        public static readonly string[] Names = { "Water", "Sand", "Grass", "Forest", "Mountain" };

        /// <summary> Share of each biome in <paramref name="map"/> (0..1) </summary>
        public static float[] Composition(Biome[,] map)
        {
            var counts = new float[Count];
            foreach (var biome in map) counts[(int)biome]++;
            for (int i = 0; i < Count; i++) counts[i] /= map.Length;
            return counts;
        }

    }
}
