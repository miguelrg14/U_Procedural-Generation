// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace ProcGen.MapGenerators
{
    public enum WfcStatus { Running, Done, Contradiction }

    /// <summary>
    ///     Wave function collapse with road tiles. A tile is the set of its sides a road leaves through (bit 1 north,
    ///     2 east, 4 south, 8 west), so there are 16: empty, dead ends, straights, corners, T junctions and a crossing.
    ///     Two tiles fit side by side if both or neither have a road on the shared side (roads may leave the map).
    ///     Every cell starts able to be any tile. Each step:
    ///     <list type="number">
    ///         <item>observe: pick the undecided cell with the lowest entropy (fewest, least balanced options) and fix it
    ///               to one of its tiles, at random by weight</item>
    ///         <item>propagate: drop from its neighbours the tiles that no longer fit, and keep spreading while cells
    ///               lose options</item>
    ///     </list>
    ///     The rule is only about neighbours, yet every road in the result is connected end to end.
    /// </summary>
    public class WaveFunctionCollapse
    {
        public const int North = 1, East = 2, South = 4, West = 8;
        public const int TileCount = 16;

        public int Width { get; }
        public int Height { get; }
        public WfcStatus Status { get; private set; }
        /// <summary> Cells with a single tile left </summary>
        public int Decided { get; private set; }
        public int Observations { get; private set; }
        /// <summary> Tiles removed by propagation so far </summary>
        public int Eliminations { get; private set; }
        /// <summary> Last cell observed (-1 before the first) </summary>
        public (int x, int y) LastObserved { get; private set; } = (-1, -1);

        /// <summary> Relative chance of each tile when a cell is observed (index = tile) </summary>
        public readonly float[] Weights = DefaultWeights();

        const int AllTiles = (1 << TileCount) - 1;
        static readonly (int dx, int dy, int side)[] Sides = { (0, -1, North), (1, 0, East), (0, 1, South), (-1, 0, West) };
        // For each direction and tile: mask of the tiles that fit next to it on that side (after Sides: it uses it)
        static readonly int[,] Fits = BuildFits();

        readonly int[] options;
        readonly Random rng;
        readonly Stack<int> pending = new Stack<int>();

        public WaveFunctionCollapse(int width, int height, int seed)
        {
            Width = width;
            Height = height;
            rng = new Random(seed);
            options = new int[width * height];
            for (int i = 0; i < options.Length; i++) options[i] = AllTiles;
            Status = WfcStatus.Running;
        }

        /// <summary> Bit mask of the tiles cell (x, y) can still be </summary>
        public int Options(int x, int y) => options[x + y * Width];
        public int OptionCount(int x, int y) => BitCount(Options(x, y));
        public bool IsDecided(int x, int y) => OptionCount(x, y) == 1;

        /// <summary> The tile of a decided cell, or -1 </summary>
        public int TileAt(int x, int y)
        {
            int mask = Options(x, y);
            if (BitCount(mask) != 1) return -1;
            int t = 0;
            while ((mask & (1 << t)) == 0) t++;
            return t;
        }

        /// <summary> True if tile <paramref name="b"/> may sit on side <paramref name="side"/> of tile <paramref name="a"/> </summary>
        public static bool Fit(int a, int side, int b) => (Fits[SideIndex(side), a] & (1 << b)) != 0;

        /// <summary> Shannon entropy of the options of a cell, weighted: 0 when decided </summary>
        public float Entropy(int x, int y)
        {
            int mask = Options(x, y);
            float sum = 0f, sumLog = 0f;
            for (int t = 0; t < TileCount; t++)
            {
                if ((mask & (1 << t)) == 0) continue;
                sum += Weights[t];
                sumLog += Weights[t] * (float)Math.Log(Weights[t]);
            }
            return sum <= 0f ? 0f : Math.Max(0f, (float)Math.Log(sum) - sumLog / sum);
        }

        /// <summary> Observes one cell and propagates. Returns the status afterwards </summary>
        public WfcStatus Step()
        {
            if (Status != WfcStatus.Running) return Status;

            int cell = LowestEntropyCell();
            if (cell < 0)
            {
                Status = WfcStatus.Done;
                return Status;
            }

            options[cell] = 1 << PickTile(options[cell]);
            Observations++;
            LastObserved = (cell % Width, cell / Width);
            pending.Push(cell);
            Propagate();
            CountDecided();
            if (Status == WfcStatus.Running && Decided == options.Length) Status = WfcStatus.Done;
            return Status;
        }

        /// <summary> Runs until done or stuck </summary>
        public WfcStatus Run()
        {
            while (Step() == WfcStatus.Running) { }
            return Status;
        }

        /// <summary> Tile of every cell (-1 where undecided) </summary>
        public int[,] Result()
        {
            var map = new int[Width, Height];
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                map[x, y] = TileAt(x, y);
            return map;
        }

        /// <summary> True if every pair of neighbouring tiles of a finished map fits </summary>
        public static bool IsConsistent(int[,] tiles)
        {
            int width = tiles.GetLength(0), height = tiles.GetLength(1);
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                int t = tiles[x, y];
                if (t < 0) return false;
                foreach (var (dx, dy, side) in Sides)
                {
                    int nx = x + dx, ny = y + dy;
                    bool inside = nx >= 0 && ny >= 0 && nx < width && ny < height;
                    if (inside && !Fit(t, side, tiles[nx, ny])) return false;
                }
            }
            return true;
        }

        int LowestEntropyCell()
        {
            int best = -1;
            float bestEntropy = float.MaxValue;
            for (int i = 0; i < options.Length; i++)
            {
                if (BitCount(options[i]) <= 1) continue;
                // A little noise breaks ties at random instead of always scanning from the corner
                float entropy = Entropy(i % Width, i / Width) + (float)rng.NextDouble() * 1e-3f;
                if (entropy < bestEntropy)
                {
                    bestEntropy = entropy;
                    best = i;
                }
            }
            return best;
        }

        int PickTile(int mask)
        {
            float total = 0f;
            for (int t = 0; t < TileCount; t++)
                if ((mask & (1 << t)) != 0) total += Weights[t];
            float r = (float)rng.NextDouble() * total;
            int last = 0;
            for (int t = 0; t < TileCount; t++)
            {
                if ((mask & (1 << t)) == 0) continue;
                last = t;
                r -= Weights[t];
                if (r <= 0f) return t;
            }
            return last;
        }

        void Propagate()
        {
            while (pending.Count > 0)
            {
                int cell = pending.Pop();
                int x = cell % Width, y = cell / Width;
                for (int s = 0; s < 4; s++)
                {
                    var (dx, dy, _) = Sides[s];
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;

                    // Everything the neighbour may be, given what this cell can still be
                    int allowed = 0;
                    for (int t = 0; t < TileCount; t++)
                        if ((options[cell] & (1 << t)) != 0) allowed |= Fits[s, t];

                    int i = nx + ny * Width;
                    int reduced = options[i] & allowed;
                    if (reduced == options[i]) continue;
                    Eliminations += BitCount(options[i]) - BitCount(reduced);
                    options[i] = reduced;
                    if (reduced == 0)
                    {
                        Status = WfcStatus.Contradiction;
                        pending.Clear();
                        return;
                    }
                    pending.Push(i);
                }
            }
        }

        void CountDecided()
        {
            int count = 0;
            foreach (int mask in options) if (BitCount(mask) == 1) count++;
            Decided = count;
        }

        static int SideIndex(int side) => side switch { North => 0, East => 1, South => 2, _ => 3 };
        static int Opposite(int side) => side switch { North => South, East => West, South => North, _ => East };

        static int[,] BuildFits()
        {
            var fits = new int[4, TileCount];
            for (int s = 0; s < 4; s++)
            {
                int side = Sides[s].side, back = Opposite(side);
                for (int a = 0; a < TileCount; a++)
                for (int b = 0; b < TileCount; b++)
                    if (((a & side) != 0) == ((b & back) != 0)) fits[s, a] |= 1 << b;
            }
            return fits;
        }

        /// <summary> Mostly open ground and long straight roads; junctions are rarer and dead ends rarest </summary>
        static float[] DefaultWeights()
        {
            var weights = new float[TileCount];
            for (int t = 0; t < TileCount; t++)
            {
                weights[t] = BitCount(t) switch
                {
                    0 => 12f,
                    1 => 0.12f,
                    2 => t == (North | South) || t == (East | West) ? 2.2f : 1f,
                    3 => 0.35f,
                    _ => 0.15f,
                };
            }
            return weights;
        }

        public static int BitCount(int mask)
        {
            int count = 0;
            while (mask != 0) { mask &= mask - 1; count++; }
            return count;
        }
    }
}
