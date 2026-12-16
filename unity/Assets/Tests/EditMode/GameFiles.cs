using System.Collections.Generic;
using GravityCourier.Core;

namespace GravityCourier.Tests
{
    /// <summary>
    /// Loads the level and route text files. Inside Unity it uses Resources;
    /// under plain .NET (dotnet/Tests) it reads the same files from disk.
    /// </summary>
    public static class GameFiles
    {
        public const int LevelCount = 6;

        public static string LevelName(int index) => $"level{index + 1:00}";

        public static string Text(string folder, int index)
        {
#if UNITY_5_3_OR_NEWER
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>(folder + "/" + LevelName(index));
            return asset == null ? null : asset.text;
#else
            var path = System.IO.Path.Combine(ResourcesDir(), folder, LevelName(index) + ".txt");
            return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : null;
#endif
        }

#if !UNITY_5_3_OR_NEWER
        static string ResourcesDir()
        {
            var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null)
            {
                var candidate = System.IO.Path.Combine(dir.FullName, "unity", "Assets", "Resources");
                if (System.IO.Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new System.IO.DirectoryNotFoundException("unity/Assets/Resources not found above " + System.AppContext.BaseDirectory);
        }
#endif

        public static Level Level(int index) => Core.Level.Parse(Text("Levels", index));

        public static List<Input> Route(int index) => Core.Route.Parse(Text("Routes", index));

        public static IEnumerable<int> AllLevels()
        {
            for (int i = 0; i < LevelCount; i++) yield return i;
        }
    }
}
