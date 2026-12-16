using System;
using System.Collections.Generic;

namespace GravityCourier.Core
{
    /// <summary>Input for one fixed step (1/60 s).</summary>
    public struct Input
    {
        public int Move;   // -1 left, 0 none, +1 right
        public bool Flip;  // flip gravity this step (only works while standing on a floor or ceiling)

        public Input(int move, bool flip) { Move = move; Flip = flip; }
    }

    public enum SimEvent { None, Flipped, Picked, Delivered, Died, Finished }

    /// <summary>
    /// The whole game rule set: movement, gravity flips, parcels, hazards and the clock.
    /// Integer maths only (positions in sub-units, one tile = 600), so a run gives the same result on
    /// .NET, Mono and WebGL, and a recorded list of inputs always replays the same way.
    /// </summary>
    public sealed class Sim
    {
        public const int StepsPerSecond = 60;
        public const int RunSpeed = 60;      // sub-units per step  (6 tiles per second)
        public const int Gravity = 7;        // sub-units per step per step
        public const int MaxFall = 140;      // sub-units per step  (14 tiles per second)
        public const int FlipKick = 24;      // speed given in the new gravity direction on a flip
        public const int BodyW = 420;        // 0.7 tile
        public const int BodyH = 540;        // 0.9 tile
        public const int PickupReach = 420;  // centre distance to pick up a parcel
        public const int SpikeInset = 120;   // spikes hurt only inside the tile minus this margin

        public readonly Level Level;
        public int X, Y;          // top-left corner of the courier's box, sub-units
        public int VX, VY;
        public int GravityDir = 1;     // +1 pulls down, -1 pulls up
        public bool Grounded;
        public int Facing = 1;
        public int Carrying = -1;      // index of the parcel being carried, or -1
        public bool[] Delivered;
        public int Steps;              // fixed steps since the level started
        public int Deaths;
        public int Flips;
        public bool Finished;
        public readonly List<(int step, SimEvent ev)> Log = new List<(int step, SimEvent ev)>();

        public Sim(Level level)
        {
            Level = level;
            Delivered = new bool[level.Parcels.Count];
            Respawn();
        }

        public int DeliveredCount { get { int n = 0; foreach (var d in Delivered) if (d) n++; return n; } }
        public double Seconds => Steps / (double)StepsPerSecond;

        void Respawn()
        {
            X = Level.StartX * Level.Sub + (Level.Sub - BodyW) / 2;
            Y = Level.StartY * Level.Sub + (Level.Sub - BodyH);
            VX = VY = 0;
            GravityDir = 1;
            Grounded = false;
            Carrying = -1;
        }

        /// <summary>Advance one fixed step. Returns the most important event of the step.</summary>
        public SimEvent Step(Input input)
        {
            if (Finished) return SimEvent.None;
            Steps++;
            var ev = SimEvent.None;

            if (input.Flip && Grounded)
            {
                GravityDir = -GravityDir;
                VY = FlipKick * GravityDir;
                Grounded = false;
                Flips++;
                ev = SimEvent.Flipped;
            }

            int move = Math.Sign(input.Move);
            if (move != 0) Facing = move;
            VX = move * RunSpeed;
            VY += Gravity * GravityDir;
            if (VY > MaxFall) VY = MaxFall;
            if (VY < -MaxFall) VY = -MaxFall;

            MoveX(VX);
            Grounded = MoveY(VY);

            if (TouchesSpikes())
            {
                Deaths++;
                Respawn();
                Log.Add((Steps, SimEvent.Died));
                return SimEvent.Died;
            }

            int cx = X + BodyW / 2, cy = Y + BodyH / 2;
            if (Carrying < 0)
            {
                for (int i = 0; i < Level.Parcels.Count; i++)
                {
                    if (Delivered[i]) continue;
                    var (px, py) = Level.Parcels[i];
                    int dx = px * Level.Sub + Level.Sub / 2 - cx, dy = py * Level.Sub + Level.Sub / 2 - cy;
                    if (Math.Abs(dx) <= PickupReach && Math.Abs(dy) <= PickupReach)
                    {
                        Carrying = i;
                        ev = SimEvent.Picked;
                        break;
                    }
                }
            }
            else if (Overlaps(Tile.Drop))
            {
                Delivered[Carrying] = true;
                Carrying = -1;
                ev = SimEvent.Delivered;
                if (DeliveredCount == Delivered.Length)
                {
                    Finished = true;
                    ev = SimEvent.Finished;
                }
            }
            if (ev != SimEvent.None) Log.Add((Steps, ev));
            return ev;
        }

        void MoveX(int dx)
        {
            if (dx == 0) return;
            X += dx;
            int top = Y / Level.Sub, bottom = (Y + BodyH - 1) / Level.Sub;
            if (dx > 0)
            {
                int col = (X + BodyW - 1) / Level.Sub;
                for (int r = top; r <= bottom; r++)
                    if (Level.IsSolid(col, r)) { X = col * Level.Sub - BodyW; return; }
            }
            else
            {
                int col = FloorDiv(X, Level.Sub);
                for (int r = top; r <= bottom; r++)
                    if (Level.IsSolid(col, r)) { X = (col + 1) * Level.Sub; return; }
            }
        }

        /// <summary>Moves vertically; returns true when the courier lands on a surface in the gravity direction.</summary>
        bool MoveY(int dy)
        {
            if (dy == 0) return Touching(GravityDir);
            Y += dy;
            int left = X / Level.Sub, right = (X + BodyW - 1) / Level.Sub;
            if (dy > 0)
            {
                int row = (Y + BodyH - 1) / Level.Sub;
                for (int c = left; c <= right; c++)
                    if (Level.IsSolid(c, row)) { Y = row * Level.Sub - BodyH; VY = 0; return GravityDir > 0; }
            }
            else
            {
                int row = FloorDiv(Y, Level.Sub);
                for (int c = left; c <= right; c++)
                    if (Level.IsSolid(c, row)) { Y = (row + 1) * Level.Sub; VY = 0; return GravityDir < 0; }
            }
            return false;
        }

        bool Touching(int dir)
        {
            int left = X / Level.Sub, right = (X + BodyW - 1) / Level.Sub;
            int row = dir > 0 ? (Y + BodyH) / Level.Sub : FloorDiv(Y - 1, Level.Sub);
            for (int c = left; c <= right; c++)
                if (Level.IsSolid(c, row)) return true;
            return false;
        }

        bool Overlaps(Tile t)
        {
            int x0 = X / Level.Sub, x1 = (X + BodyW - 1) / Level.Sub;
            int y0 = Y / Level.Sub, y1 = (Y + BodyH - 1) / Level.Sub;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (Level.At(x, y) == t) return true;
            return false;
        }

        bool TouchesSpikes()
        {
            int x0 = X / Level.Sub, x1 = (X + BodyW - 1) / Level.Sub;
            int y0 = Y / Level.Sub, y1 = (Y + BodyH - 1) / Level.Sub;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (Level.At(x, y) != Tile.Spikes) continue;
                    int sx0 = x * Level.Sub + SpikeInset, sx1 = (x + 1) * Level.Sub - SpikeInset;
                    int sy0 = y * Level.Sub + SpikeInset, sy1 = (y + 1) * Level.Sub - SpikeInset;
                    if (X < sx1 && X + BodyW > sx0 && Y < sy1 && Y + BodyH > sy0) return true;
                }
            return false;
        }

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        /// <summary>Stars: 3 for finishing within par with no deaths, 2 within par, 1 otherwise.</summary>
        public int Stars()
        {
            if (!Finished) return 0;
            bool inPar = Seconds <= Level.ParSeconds;
            if (inPar && Deaths == 0) return 3;
            return inPar ? 2 : 1;
        }

        /// <summary>Score: 1000 per parcel, 50 per second under par, minus 250 per death, never below 0.</summary>
        public int Score()
        {
            int s = DeliveredCount * 1000;
            if (Finished) s += Math.Max(0, (int)((Level.ParSeconds - Seconds) * 50));
            s -= Deaths * 250;
            return Math.Max(0, s);
        }
    }
}
