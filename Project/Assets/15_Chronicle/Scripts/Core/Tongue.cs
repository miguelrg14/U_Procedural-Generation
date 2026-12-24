// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;

namespace ProcGen.Chronicle
{
    /// <summary>
    ///     The speech of a people. A name is kept as it was first said (its root), and how it is said in a given year comes
    ///     from the changes of sound the tongue has gone through by then. So all its names move together, as real ones do
    /// </summary>
    public sealed class Tongue
    {
        static readonly string[][] Onsets =
        {
            new[] { "t", "th", "l", "r", "n", "v", "s", "d", "m", "h" },
            new[] { "k", "g", "d", "r", "br", "gr", "kr", "sk", "b", "h" },
            new[] { "p", "m", "n", "l", "w", "s", "k", "t", "f", "j" },
            new[] { "z", "kh", "sh", "q", "b", "d", "m", "r", "y", "n" },
            new[] { "c", "v", "f", "l", "m", "p", "s", "t", "cl", "pr" },
            new[] { "ts", "ch", "x", "n", "y", "t", "k", "p", "m", "tl" },
        };
        static readonly string[][] Vowels =
        {
            new[] { "a", "e", "i", "ae", "o", "e" }, new[] { "a", "o", "u", "a", "i", "o" }, new[] { "a", "a", "i", "u", "o", "ai" },
            new[] { "a", "a", "i", "u", "e", "a" }, new[] { "a", "e", "i", "o", "ia", "u" }, new[] { "a", "e", "i", "o", "u", "ua" },
        };
        static readonly string[][] Codas =
        {
            new[] { "n", "r", "l", "th", "s" }, new[] { "k", "r", "g", "rn", "nd" }, new[] { "n", "n", "m", "l", "" },
            new[] { "r", "n", "sh", "d", "m" }, new[] { "r", "s", "n", "l", "x" }, new[] { "l", "n", "c", "tl", "sh" },
        };

        /// <summary> A change of sound: what, into what, and where: 0 anywhere, 1 between vowels, 2 at the start, 3 at the end, 4 before e or i </summary>
        static readonly (string from, string to, int where)[] Changes =
        {
            ("p", "f", 2), ("t", "d", 1), ("k", "ch", 4), ("s", "h", 2), ("b", "v", 1), ("a", "o", 3), ("e", "", 3), ("o", "ue", 1), ("u", "y", 0), ("th", "t", 0),
            ("d", "dh", 1), ("g", "gh", 1), ("ai", "ei", 0), ("m", "n", 3), ("l", "ll", 1), ("kh", "h", 0), ("w", "v", 0), ("ae", "e", 0), ("r", "rr", 1), ("c", "g", 1),
            ("z", "s", 0), ("q", "k", 0), ("i", "e", 3), ("sh", "s", 0), ("a", "e", 4), ("v", "w", 2), ("ch", "sh", 0), ("n", "nn", 1), ("f", "h", 2), ("y", "i", 0),
        };

        public readonly int Family;
        /// <summary> Which changes of sound, and in which year each one happens </summary>
        public readonly List<(int change, int year)> Drift = new List<(int, int)>();
        readonly string[] onset, vowel, coda, townEnd, riverEnd, maleEnd, femaleEnd;
        readonly Dictionary<(string, int), string> said = new Dictionary<(string, int), string>();
        readonly HashSet<string> used;

        /// <param name="used">Names already given in this world, whoever gave them</param>
        public Tongue(System.Random random, int family, int years, HashSet<string> used)
        {
            Family = family % Onsets.Length; this.used = used;
            onset = Some(random, Onsets[Family], 7); vowel = Some(random, Vowels[Family], 4); coda = Some(random, Codas[Family], 4);
            string End() => Pick(random, vowel) + Pick(random, coda);
            string Full() => Pick(random, onset) + End();
            townEnd = new[] { Full(), Full(), Full() };
            riverEnd = new[] { End(), End() };
            maleEnd = new[] { Pick(random, coda), "o" + Pick(random, coda), "" };
            femaleEnd = new[] { "a", "e", "i" + Pick(random, coda) + "a" };
            // Only changes that this tongue has something to change with
            var can = new List<int>();
            for (int i = 0; i < Changes.Length; i++)
                if (System.Array.IndexOf(onset, Changes[i].from) >= 0 || System.Array.IndexOf(vowel, Changes[i].from) >= 0 || System.Array.IndexOf(coda, Changes[i].from) >= 0) can.Add(i);
            for (int year = 60 + random.Next(50); year < years && can.Count > 0; year += 70 + random.Next(60))
            {
                int k = random.Next(can.Count);
                Drift.Add((can[k], year));
                can.RemoveAt(k);
            }
        }

        static string Pick(System.Random random, string[] from) => from[random.Next(from.Length)];

        static string[] Some(System.Random random, string[] from, int count)
        {
            var list = new List<string>(from);
            while (list.Count > count) list.RemoveAt(random.Next(list.Count));
            return list.ToArray();
        }

        /// <summary> A new root: 0 a town, 1 a river, 2 a man, 3 a woman, 4 a land or a house, 5 a thing or a faith </summary>
        public string Root(System.Random random, int kind)
        {
            for (int tries = 0; ; tries++)
            {
                var word = new StringBuilder();
                word.Append(Pick(random, onset)).Append(Pick(random, vowel));
                if (random.NextDouble() < 0.45) word.Append(Pick(random, coda));
                switch (kind)
                {
                    case 0: word.Append(random.NextDouble() < 0.75 ? Pick(random, townEnd) : Pick(random, onset) + Pick(random, vowel)); break;
                    case 1: word.Append(Pick(random, onset)).Append(Pick(random, riverEnd)); break;
                    case 2: word.Append(Pick(random, onset)).Append(Pick(random, maleEnd)); break;
                    case 3: word.Append(Pick(random, onset)).Append(Pick(random, femaleEnd)); break;
                    default: word.Append(Pick(random, onset)).Append(Pick(random, vowel)).Append(Pick(random, coda)); break;
                }
                string root = word.ToString();
                if (tries < 200 && (root.Length < 4 || root.Length > 9 + tries / 40 || Clumsy(root) || English(root))) continue;
                // People are named after their grandparents; towns and lands are not
                if (kind != 2 && kind != 3 && !used.Add(root))
                {
                    if (tries < 400) continue;
                    root += Pick(random, vowel) + Pick(random, coda);
                }
                return root;
            }
        }

        static readonly string[] Words = { "north", "south", "east", "west", "ass", "tit", "fart", "piss", "shit", "cum", "dick", "cock", "anus", "rape", "nazi", "slut", "fuk", "fuc", "poo", "pee", "sex", "turd", "crap", "butt", "none", "mason", "fume", "pits", "dike", "hell", "damn", "kill", "dead", "bum" };

        static bool English(string s)
        {
            foreach (var w in Words) if (s.Contains(w)) return true;
            return s == "dade" || s == "mane" || s == "dire" || s == "rude" || s == "bore";
        }

        /// <summary> Three equal letters, three consonant groups in a row or a piece said twice, that nobody would say </summary>
        static bool Clumsy(string s)
        {
            int hard = 0;
            for (int i = 0; i < s.Length; i++)
            {
                // "th", "sh", "ch", "kh" and "ts" are one sound each
                bool pair = i > 0 && (s[i] == 'h' && "tsck".IndexOf(s[i - 1]) >= 0 || s[i] == 's' && s[i - 1] == 't');
                hard = "aeiouy".IndexOf(s[i]) < 0 ? hard + (pair ? 0 : 1) : 0;
                if (hard > 2 || i > 1 && s[i] == s[i - 1] && s[i] == s[i - 2]) return true;
                if (i > 2 && s[i] == s[i - 2] && s[i - 1] == s[i - 3]) return true;
            }
            return false;
        }

        /// <summary> How the root is said in a year, with its capital letter </summary>
        public string Say(string root, int year)
        {
            int done = 0;
            while (done < Drift.Count && Drift[done].year <= year) done++;
            if (said.TryGetValue((root, done), out string known)) return known;
            string word = root;
            for (int i = 0; i < done; i++) word = Apply(word, Changes[Drift[i].change]);
            word = char.ToUpperInvariant(word[0]) + word.Substring(1);
            said[(root, done)] = word;
            return word;
        }

        static bool Vowel(string s, int i) => i >= 0 && i < s.Length && "aeiouy".IndexOf(s[i]) >= 0;

        static string Apply(string word, (string from, string to, int where) change)
        {
            var result = new StringBuilder();
            int i = 0;
            while (i < word.Length)
            {
                int end = i + change.from.Length;
                bool here = end <= word.Length && string.CompareOrdinal(word, i, change.from, 0, change.from.Length) == 0;
                if (here)
                    here = change.where switch
                    {
                        1 => Vowel(word, i - 1) && Vowel(word, end),
                        2 => i == 0,
                        3 => end == word.Length && word.Length > 4,
                        4 => end < word.Length && (word[end] == 'e' || word[end] == 'i'),
                        _ => true,
                    };
                if (here) { result.Append(change.to); i = end; }
                else result.Append(word[i++]);
            }
            return result.ToString();
        }
    }
}
