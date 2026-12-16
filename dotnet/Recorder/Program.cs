using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GravityCourier.Core;

// Usage: dotnet run --project dotnet/Recorder [-- --out site/data/recording.json] [--date 2026-12-16T20:00:00Z]
// Replays unity/Assets/Resources/Routes/levelNN.txt on the levels in unity/Assets/Resources/Levels
// and records the courier's state after every fixed step (60 per second).

string root = FindRoot();
string outPath = Path.Combine(root, "site", "data", "recording.json");
string date = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--out") outPath = Path.GetFullPath(args[i + 1]);
    if (args[i] == "--date") date = args[i + 1];
}

string res = Path.Combine(root, "unity", "Assets", "Resources");
var levels = new System.Collections.Generic.List<object>();
for (int n = 1; n <= 6; n++)
{
    string name = $"level{n:00}";
    string levelText = File.ReadAllText(Path.Combine(res, "Levels", name + ".txt"));
    string routeText = File.ReadAllText(Path.Combine(res, "Routes", name + ".txt"));
    var level = Level.Parse(levelText);
    var inputs = Route.Parse(routeText);
    var frames = new System.Collections.Generic.List<int[]>();
    var sim = Route.Replay(level, inputs, s =>
    {
        int mask = 0;
        for (int i = 0; i < s.Delivered.Length; i++) if (s.Delivered[i]) mask |= 1 << i;
        var last = s.Log.Count > 0 && s.Log[s.Log.Count - 1].step == s.Steps ? (int)s.Log[s.Log.Count - 1].ev : 0;
        frames.Add(new[] { s.X, s.Y, s.GravityDir, s.Facing, s.Carrying, mask, last });
    });
    var grid = levelText.Replace("\r", "").Split('\n').Where(l => l.StartsWith("#") || l.StartsWith(".")).ToArray();
    levels.Add(new
    {
        file = name,
        name = level.Name,
        par = level.ParSeconds,
        grid,
        parcels = level.Parcels.Select(p => new[] { p.x, p.y }).ToArray(),
        drops = level.Drops.Select(p => new[] { p.x, p.y }).ToArray(),
        route = Route.Format(inputs),
        frames,
        result = new
        {
            finished = sim.Finished,
            seconds = Math.Round(sim.Seconds, 2),
            steps = sim.Steps,
            flips = sim.Flips,
            deaths = sim.Deaths,
            stars = sim.Stars(),
            score = sim.Score(),
        },
    });
    Console.WriteLine($"{name} {level.Name}: finished {sim.Finished}, {sim.Seconds:0.00} s, {sim.Flips} flips, {sim.Deaths} deaths, {sim.Stars()} stars, score {sim.Score()}, {frames.Count} frames");
}

var doc = new
{
    what = "Recording of a real run: each level's solver route played through the game's rule code (GravityCourier.Core) under .NET. Not the Unity build.",
    recorded_at = date,
    runtime = ".NET " + Environment.Version,
    core_source_sha256 = CoreHash(Path.Combine(root, "unity", "Assets", "Scripts", "Core")),
    sub_units_per_tile = Level.Sub,
    body = new[] { Sim.BodyW, Sim.BodyH },
    steps_per_second = Sim.StepsPerSecond,
    frame_fields = new[] { "x", "y", "gravity", "facing", "carrying", "delivered_mask", "event" },
    events = Enum.GetNames(typeof(SimEvent)),
    levels,
};
Directory.CreateDirectory(Path.GetDirectoryName(outPath));
File.WriteAllText(outPath, JsonSerializer.Serialize(doc));
Console.WriteLine($"wrote {outPath} ({new FileInfo(outPath).Length} bytes)");

static string CoreHash(string dir)
{
    using var sha = SHA256.Create();
    var sb = new StringBuilder();
    foreach (var f in Directory.GetFiles(dir, "*.cs").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal))
        sb.Append(Path.GetFileName(f)).Append('\n').Append(File.ReadAllText(f).Replace("\r", "")).Append('\n');
    return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
}

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d != null && !Directory.Exists(Path.Combine(d.FullName, "unity", "Assets"))) d = d.Parent;
    if (d == null) throw new DirectoryNotFoundException("project root not found");
    return d.FullName;
}
