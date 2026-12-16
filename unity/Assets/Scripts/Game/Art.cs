using GravityCourier.Core;
using UnityEngine;

namespace GravityCourier.Game
{
    /// <summary>
    /// Draws every picture in code (level board, courier, parcel) so the project needs no image files.
    /// One world unit is one tile. The same colours are used by the replay page in site/.
    /// </summary>
    public static class Art
    {
        public const int TilePx = 16;
        public static readonly Color32 Sky = new Color32(15, 22, 38, 255);
        public static readonly Color32 Wall = new Color32(44, 62, 102, 255);
        public static readonly Color32 WallEdge = new Color32(74, 106, 168, 255);
        public static readonly Color32 Spike = new Color32(224, 90, 90, 255);
        public static readonly Color32 DropFill = new Color32(30, 70, 55, 255);
        public static readonly Color32 DropEdge = new Color32(63, 191, 127, 255);
        public static readonly Color32 Parcel = new Color32(240, 181, 66, 255);
        public static readonly Color32 ParcelTape = new Color32(150, 100, 30, 255);
        public static readonly Color32 Body = new Color32(232, 238, 247, 255);
        public static readonly Color32 Visor = new Color32(90, 209, 230, 255);
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>The level board as one sprite; its pivot is the centre of the board.</summary>
        public static Sprite Board(Level level)
        {
            int w = level.Width * TilePx, h = level.Height * TilePx;
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Sky;
            for (int ty = 0; ty < level.Height; ty++)
                for (int tx = 0; tx < level.Width; tx++)
                {
                    var tile = level.At(tx, ty);
                    for (int j = 0; j < TilePx; j++)
                        for (int i = 0; i < TilePx; i++)
                        {
                            Color32 c = Sky;
                            switch (tile)
                            {
                                case Tile.Wall:
                                    bool openAbove = !level.IsSolid(tx, ty - 1) && j < 2;
                                    bool openBelow = !level.IsSolid(tx, ty + 1) && j >= TilePx - 2;
                                    c = openAbove || openBelow ? WallEdge : Wall;
                                    break;
                                case Tile.Spikes:
                                    // two small triangles that point away from the nearest wall
                                    bool up = level.IsSolid(tx, ty + 1) || !level.IsSolid(tx, ty - 1);
                                    int row = up ? TilePx - 1 - j : j;  // distance from the spike base
                                    int k = i % (TilePx / 2);
                                    int half = TilePx / 4;
                                    if (row < TilePx - 2 && System.Math.Abs(k - half) * 2 <= (TilePx - 2 - row) / 2) c = Spike;
                                    break;
                                case Tile.Drop:
                                    bool edge = i < 1 || j < 1 || i >= TilePx - 1 || j >= TilePx - 1;
                                    c = edge ? DropEdge : DropFill;
                                    break;
                            }
                            // texture rows start at the bottom, level rows start at the top
                            int x = tx * TilePx + i, y = (level.Height - 1 - ty) * TilePx + (TilePx - 1 - j);
                            px[y * w + x] = c;
                        }
                }
            var tex = NewTex(w, h);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), TilePx);
        }

        /// <summary>The courier, 0.7 x 0.9 tiles, drawn upright; the renderer flips it when gravity points up.</summary>
        public static Sprite Courier()
        {
            const int w = 14, h = 18;
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Clear;
            void Rect(int x0, int y0, int x1, int y1, Color32 c)
            {
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px[y * w + x] = c;
            }
            Rect(3, 0, 6, 4, Body);    // legs
            Rect(8, 0, 11, 4, Body);
            Rect(2, 4, 12, 13, Body);  // body
            Rect(3, 13, 11, 18, Body); // head
            Rect(6, 14, 11, 16, Visor);
            var tex = NewTex(w, h);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 20);
        }

        /// <summary>A parcel, 0.6 tiles square.</summary>
        public static Sprite ParcelBox()
        {
            const int s = 12;
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    px[y * s + x] = (x == s / 2 || y == s / 2 || x == 0 || y == 0 || x == s - 1 || y == s - 1) ? ParcelTape : Parcel;
            var tex = NewTex(s, s);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 20);
        }
    }
}
