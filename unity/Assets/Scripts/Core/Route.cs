using System;
using System.Collections.Generic;
using System.Text;

namespace GravityCourier.Core
{
    /// <summary>
    /// A recorded list of inputs, one entry per fixed step, written compactly as text:
    /// "R40 FN1 L12" means 40 steps right, then one step with no move and a gravity flip, then 12 steps left.
    /// An 'F' before the letter flips on the first step of that run only.
    /// </summary>
    public static class Route
    {
        public static List<Input> Parse(string text)
        {
            var inputs = new List<Input>();
            foreach (var fullLine in text.Split('\n'))
            {
                // "//" starts a comment that runs to the end of the line
                int cut = fullLine.IndexOf("//", StringComparison.Ordinal);
                var line = cut >= 0 ? fullLine.Substring(0, cut) : fullLine;
                foreach (var raw in line.Split(new[] { ' ', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    AddToken(inputs, raw);
            }
            return inputs;
        }

        static void AddToken(List<Input> inputs, string raw)
        {
            int i = 0;
            bool flip = false;
            if (raw[i] == 'F') { flip = true; i++; }
            int move;
            switch (raw[i])
            {
                case 'L': move = -1; break;
                case 'R': move = 1; break;
                case 'N': move = 0; break;
                default: throw new FormatException($"bad route token '{raw}'");
            }
            if (!int.TryParse(raw.Substring(i + 1), out int count)) throw new FormatException($"bad route token '{raw}'");
            if (count <= 0) throw new FormatException($"bad route token '{raw}'");
            for (int k = 0; k < count; k++) inputs.Add(new Input(move, flip && k == 0));
        }

        public static string Format(IList<Input> inputs)
        {
            var sb = new StringBuilder();
            int i = 0;
            while (i < inputs.Count)
            {
                var first = inputs[i];
                int j = i + 1;
                while (j < inputs.Count && !inputs[j].Flip && inputs[j].Move == first.Move) j++;
                if (sb.Length > 0) sb.Append(' ');
                if (first.Flip) sb.Append('F');
                sb.Append(first.Move < 0 ? 'L' : first.Move > 0 ? 'R' : 'N');
                sb.Append(j - i);
                i = j;
            }
            return sb.ToString();
        }

        /// <summary>Plays a route on a fresh Sim and returns it (finished or not).</summary>
        public static Sim Replay(Level level, IList<Input> inputs, Action<Sim> afterEachStep = null)
        {
            var sim = new Sim(level);
            foreach (var input in inputs)
            {
                sim.Step(input);
                afterEachStep?.Invoke(sim);
                if (sim.Finished) break;
            }
            return sim;
        }
    }
}
