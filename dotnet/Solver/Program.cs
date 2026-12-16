using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GravityCourier.Core;

// Finds a route through each level with a breadth-first search over short held inputs, using the
// game's own Sim, and writes it to unity/Assets/Resources/Routes. It proves every level can be finished,
// and the routes drive the Unity PlayMode test and the recorded replay on the web page.
//
//   dotnet run --project dotnet/Solver -- <levels dir> <routes dir> [level names...]
static class Program
{
    const int Hold = 6;   // steps each search action is held

    static int Main(string[] args)
    {
        string levels = args.Length > 0 ? args[0] : "unity/Assets/Resources/Levels";
        string routes = args.Length > 1 ? args[1] : "unity/Assets/Resources/Routes";
        var names = args.Skip(2).ToList();
        if (names.Count == 0)
            names = Directory.GetFiles(levels, "level*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToList();
        Directory.CreateDirectory(routes);
        int failed = 0;
        foreach (var name in names)
        {
            var level = Level.Parse(File.ReadAllText(Path.Combine(levels, name + ".txt")));
            var sw = Stopwatch.StartNew();
            var (route, explored) = Solve(level);
            sw.Stop();
            if (route == null)
            {
                Console.WriteLine($"{name}: NO ROUTE ({explored} states, {sw.ElapsedMilliseconds} ms)");
                failed++;
                continue;
            }
            var sim = Route.Replay(level, route);
            string text = Route.Format(route);
            File.WriteAllText(Path.Combine(routes, name + ".txt"),
                $"// {level.Name}: found by dotnet/Solver, {sim.Seconds:F2} s, {sim.Flips} flips, par {level.ParSeconds} s\n{text}\n");
            Console.WriteLine($"{name}: {sim.Seconds:F2} s (par {level.ParSeconds}), {sim.Flips} flips, deaths {sim.Deaths}, " +
                              $"finished {sim.Finished}, {explored} states, {sw.ElapsedMilliseconds} ms");
        }
        return failed == 0 ? 0 : 1;
    }

    static readonly HashSet<int> Picked = new HashSet<int>();
    struct Node { public Sim Sim; public int Parent; public int Action; }

    static (List<GravityCourier.Core.Input>, int) Solve(Level level)
    {
        var actions = new List<(int move, bool flip)>();
        foreach (var flip in new[] { false, true })
            foreach (var move in new[] { 1, -1, 0 })
                actions.Add((move, flip));
        Picked.Clear();
        var nodes = new List<Node>();
        var seen = new HashSet<string>();
        var queue = new Queue<int>();
        nodes.Add(new Node { Sim = new Sim(level), Parent = -1, Action = -1 });
        queue.Enqueue(0);
        while (queue.Count > 0)
        {
            int at = queue.Dequeue();
            var cur = nodes[at].Sim;
            for (int a = 0; a < actions.Count; a++)
            {
                var (move, flip) = actions[a];
                if (flip && !cur.Grounded) continue;
                var sim = Clone(level, cur);
                bool died = false;
                for (int k = 0; k < Hold && !sim.Finished; k++)
                {
                    if (sim.Step(new GravityCourier.Core.Input(move, flip && k == 0)) == SimEvent.Died) { died = true; break; }
                }
                if (died) continue;
                string key = Key(sim);
                if (!seen.Add(key)) continue;
                nodes.Add(new Node { Sim = sim, Parent = at, Action = a });
                int idx = nodes.Count - 1;
                if (sim.Finished) return (Rebuild(nodes, idx, actions, level), nodes.Count);
                if (Environment.GetEnvironmentVariable("SOLVER_DEBUG") != null && sim.Carrying >= 0 && Picked.Add(sim.Carrying * 100 + sim.DeliveredCount))
                    Console.WriteLine($"  picked parcel {sim.Carrying} with {sim.DeliveredCount} delivered");
                queue.Enqueue(idx);
                if (nodes.Count > 3_000_000) return (null, nodes.Count);
            }
        }
        return (null, nodes.Count);
    }

    static string Key(Sim s)
    {
        int mask = 0;
        for (int i = 0; i < s.Delivered.Length; i++) if (s.Delivered[i]) mask |= 1 << i;
        return $"{s.X / 60},{s.Y / 60},{s.VY / 20},{s.GravityDir},{(s.Grounded ? 1 : 0)},{s.Carrying},{mask}";
    }

    static Sim Clone(Level level, Sim s)
    {
        var c = new Sim(level)
        {
            X = s.X, Y = s.Y, VX = s.VX, VY = s.VY, GravityDir = s.GravityDir, Grounded = s.Grounded,
            Facing = s.Facing, Carrying = s.Carrying, Steps = s.Steps, Deaths = s.Deaths, Flips = s.Flips,
        };
        Array.Copy(s.Delivered, c.Delivered, s.Delivered.Length);
        return c;
    }

    static List<GravityCourier.Core.Input> Rebuild(List<Node> nodes, int idx, List<(int move, bool flip)> actions, Level level)
    {
        var chain = new List<int>();
        for (int i = idx; nodes[i].Parent >= 0; i = nodes[i].Parent) chain.Add(nodes[i].Action);
        chain.Reverse();
        var inputs = new List<GravityCourier.Core.Input>();
        foreach (var a in chain)
            for (int k = 0; k < Hold; k++)
                inputs.Add(new GravityCourier.Core.Input(actions[a].move, actions[a].flip && k == 0));
        // trim the steps after the finish
        var sim = new Sim(level);
        int n = 0;
        foreach (var input in inputs) { sim.Step(input); n++; if (sim.Finished) break; }
        return inputs.Take(n).ToList();
    }
}
