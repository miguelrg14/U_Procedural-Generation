// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;

namespace ProcGen.Atlas
{
    /// <summary>
    ///     How a people speak: which sounds they have, how they put a syllable together, and which endings mean town or
    ///     river. Names of the same realm sound alike because of this, and not because they come from a list.
    /// </summary>
    public sealed class Tongue
    {
        static readonly string[][] Starts =
        {
            new[] { "b", "d", "g", "k", "l", "m", "n", "r", "s", "t", "th", "v" },
            new[] { "p", "t", "k", "m", "n", "l", "s", "h", "w" },
            new[] { "br", "d", "f", "gr", "h", "j", "k", "sk", "st", "t", "v", "n", "r" },
            new[] { "c", "d", "f", "l", "m", "n", "p", "r", "s", "t", "v", "qu", "b" },
            new[] { "z", "kh", "sh", "r", "t", "b", "m", "n", "q", "d", "h", "y" },
            new[] { "ts", "ch", "m", "n", "y", "x", "t", "k", "p", "l", "h" },
        };
        static readonly string[][] Middles =
        {
            new[] { "a", "e", "o", "ae", "i" }, new[] { "a", "a", "e", "i", "o", "u", "ai", "ua" }, new[] { "a", "e", "i", "o", "u", "y" },
            new[] { "a", "e", "i", "o", "ia", "e", "a" }, new[] { "a", "a", "i", "u", "a" }, new[] { "a", "e", "i", "o", "u" },
        };
        static readonly string[][] Ends =
        {
            new[] { "", "n", "r", "l", "th", "s" }, new[] { "", "", "", "" }, new[] { "l", "n", "r", "k", "g", "nd", "rn", "" },
            new[] { "", "", "r", "s", "n" }, new[] { "", "r", "n", "sh", "d", "m" }, new[] { "", "l", "tl", "n", "c", "" },
        };

        readonly System.Random random;
        readonly string[] start, middle, end;
        readonly List<string> town = new List<string>(), water = new List<string>();
        readonly HashSet<string> used;

        /// <param name="used">Names already given in this world, whoever gave them</param>
        public Tongue(System.Random random, int family, HashSet<string> used)
        {
            this.random = random; this.used = used;
            family %= Starts.Length;
            // Not every sound of the family: each people keeps some
            start = Some(Starts[family], 7); middle = Some(Middles[family], 4); end = Some(Ends[family], 4);
            for (int i = 0; i < 4; i++) { town.Add(Syllable(true)); if (i < 2) water.Add(Syllable(true)); }
        }

        string[] Some(string[] from, int count)
        {
            var list = new List<string>(from);
            while (list.Count > count) list.RemoveAt(random.Next(list.Count));
            return list.ToArray();
        }

        string Syllable(bool closed) => start[random.Next(start.Length)] + middle[random.Next(middle.Length)] + (closed ? end[random.Next(end.Length)] : "");

        string Word(int syllables, List<string> endings, double chance)
        {
            for (int tries = 0; ; tries++)
            {
                var word = new StringBuilder();
                for (int i = 0; i < syllables; i++) word.Append(Syllable(i == syllables - 1));
                if (endings != null && random.NextDouble() < chance) word.Append(endings[random.Next(endings.Count)]);
                string s = word.ToString();
                if (s.Length > 9 + tries / 20 || s.Length < 4 || Clumsy(s) || !used.Add(s)) continue;
                return char.ToUpperInvariant(s[0]) + s.Substring(1);
            }
        }

        /// <summary> Three equal letters, or four consonants in a row, that nobody would say </summary>
        static bool Clumsy(string s)
        {
            int hard = 0;
            for (int i = 0; i < s.Length; i++)
            {
                hard = "aeiouy".IndexOf(s[i]) < 0 ? hard + 1 : 0;
                if (hard > 3 || i > 1 && s[i] == s[i - 1] && s[i] == s[i - 2]) return true;
                if (i > 2 && s[i] == s[i - 2] && s[i - 1] == s[i - 3]) return true;
            }
            return false;
        }

        public string Town() => Word(1 + random.Next(2), town, 0.55);
        public string River() => Word(1 + random.Next(2), water, 0.6);
        public string Land() => Word(2, null, 0);
    }
}
