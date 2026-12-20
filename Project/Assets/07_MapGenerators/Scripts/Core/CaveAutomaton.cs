// Miguel Rodríguez Gallego
using System;

namespace ProcGen.MapGenerators
{
    /// <summary>
    ///     Caves from a cellular automaton: start from random walls, then every step each cell becomes rock if most of
    ///     its 8 neighbours are rock and floor if most are floor. Isolated noise disappears and the rest clumps into
    ///     caverns. Purely local: every cell only looks at its neighbours.
    /// </summary>
    public class CaveAutomaton
    {
        public int Width { get; }
        public int Height { get; }
        /// <summary> Share of rock in the random start </summary>
        public float Fill = 0.46f;
        public int Iteration { get; private set; }

        bool[,] rock;
        readonly Random rng;

        public CaveAutomaton(int width, int height, int seed)
        {
            Width = width;
            Height = height;
            rng = new Random(seed);
            Randomize();
        }

        public bool IsRock(int x, int y) => rock[x, y];

        public void Randomize()
        {
            rock = new bool[Width, Height];
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                rock[x, y] = rng.NextDouble() < Fill;
            Iteration = 0;
        }

        /// <summary> One generation of the rule: more than 4 rock neighbours makes rock, fewer than 4 makes floor </summary>
        public void Step()
        {
            var next = new bool[Width, Height];
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                int walls = RockNeighbours(x, y);
                next[x, y] = walls > 4 || (walls == 4 && rock[x, y]);
            }
            rock = next;
            Iteration++;
        }

        /// <summary> Rock among the 8 neighbours; outside the map counts as rock, so caves close at the border </summary>
        public int RockNeighbours(int x, int y)
        {
            int count = 0;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= Width || ny >= Height || rock[nx, ny]) count++;
            }
            return count;
        }

        /// <summary> Rock is mountain; floor is grass, with a band of forest along the walls </summary>
        public Biome[,] ToBiomes()
        {
            var map = new Biome[Width, Height];
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                map[x, y] = rock[x, y] ? Biome.Mountain : RockNeighbours(x, y) > 0 ? Biome.Forest : Biome.Grass;
            return map;
        }

        public float RockShare()
        {
            int count = 0;
            foreach (bool cell in rock) if (cell) count++;
            return (float)count / rock.Length;
        }
    }
}
