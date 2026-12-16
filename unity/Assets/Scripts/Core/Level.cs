using System;
using System.Collections.Generic;

namespace GravityCourier.Core
{
    /// <summary>Tile types in a level file.</summary>
    public enum Tile
    {
        Empty,
        Wall,     // '#'
        Spikes,   // '^' (hurts from any side)
        Drop,     // 'D' a delivery hatch
    }

    /// <summary>
    /// A level parsed from text. Header lines "key: value", then the grid.
    /// Grid characters: '#' wall, '.' empty, 'S' start, 'P' parcel, 'D' drop hatch, '^' spikes.
    /// Row 0 is the top row. All positions in the game are in sub-units: one tile is Level.Sub sub-units.
    /// </summary>
    public sealed class Level
    {
        public const int Sub = 600;

        public string Name = "";
        public int ParSeconds = 30;
        public int Width;
        public int Height;
        public Tile[,] Tiles = new Tile[0, 0];   // [x, y]
        public int StartX;                      // tile coordinates of the start
        public int StartY;
        public readonly List<(int x, int y)> Parcels = new List<(int x, int y)>();
        public readonly List<(int x, int y)> Drops = new List<(int x, int y)>();

        public static Level Parse(string text)
        {
            var level = new Level();
            var rows = new List<string>();
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.Length == 0) continue;
                int colon = line.IndexOf(':');
                if (rows.Count == 0 && colon > 0 && line[0] != '#' && line[0] != '.')
                {
                    var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                    var value = line.Substring(colon + 1).Trim();
                    if (key == "name") level.Name = value;
                    else if (key == "par") level.ParSeconds = int.Parse(value);
                    continue;
                }
                rows.Add(line);
            }
            if (rows.Count == 0) throw new FormatException("level has no grid");
            level.Height = rows.Count;
            level.Width = rows[0].Length;
            level.Tiles = new Tile[level.Width, level.Height];
            bool hasStart = false;
            for (int y = 0; y < level.Height; y++)
            {
                if (rows[y].Length != level.Width)
                    throw new FormatException($"row {y} has {rows[y].Length} columns, expected {level.Width}");
                for (int x = 0; x < level.Width; x++)
                {
                    char c = rows[y][x];
                    switch (c)
                    {
                        case '#': level.Tiles[x, y] = Tile.Wall; break;
                        case '^': level.Tiles[x, y] = Tile.Spikes; break;
                        case 'D': level.Tiles[x, y] = Tile.Drop; level.Drops.Add((x, y)); break;
                        case 'P': level.Parcels.Add((x, y)); break;
                        case 'S': level.StartX = x; level.StartY = y; hasStart = true; break;
                        case '.': break;
                        default: throw new FormatException($"unknown tile '{c}' at {x},{y}");
                    }
                }
            }
            if (!hasStart) throw new FormatException("level has no start 'S'");
            if (level.Parcels.Count == 0) throw new FormatException("level has no parcel 'P'");
            if (level.Drops.Count == 0) throw new FormatException("level has no drop hatch 'D'");
            return level;
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        /// <summary>Outside the grid counts as wall, so the courier can never leave the level.</summary>
        public bool IsSolid(int x, int y) => !InBounds(x, y) || Tiles[x, y] == Tile.Wall;

        public Tile At(int x, int y) => InBounds(x, y) ? Tiles[x, y] : Tile.Wall;
    }
}
