using System.Linq;
using GravityCourier.Core;
using NUnit.Framework;

namespace GravityCourier.Tests
{
    /// <summary>Rule tests. They run in the Unity Test Runner (EditMode) and under plain .NET (dotnet/Tests).</summary>
    public class SimTests
    {
        // A small room: start on the floor, a parcel two tiles right, a drop zone at the right wall, spikes in the middle of the ceiling.
        const string Room =
            "name: Test Room\n" +
            "par: 10\n" +
            "##########\n" +
            "#...^^...#\n" +
            "#........#\n" +
            "#S.P....D#\n" +
            "##########\n";

        static Sim RunSteps(Sim sim, int steps, int move = 0)
        {
            for (int i = 0; i < steps; i++) sim.Step(new Input(move, false));
            return sim;
        }

        [Test]
        public void RoomParses()
        {
            var level = Level.Parse(Room);
            Assert.AreEqual("Test Room", level.Name);
            Assert.AreEqual(10, level.ParSeconds);
            Assert.AreEqual(10, level.Width);
            Assert.AreEqual(5, level.Height);
            Assert.AreEqual((1, 3), (level.StartX, level.StartY));
            Assert.AreEqual(1, level.Parcels.Count);
            Assert.AreEqual(1, level.Drops.Count);
            Assert.AreEqual(Tile.Spikes, level.At(4, 1));
            Assert.IsTrue(level.IsSolid(-1, 0), "outside the map counts as wall");
        }

        [Test]
        public void LevelWithoutStartIsRejected()
        {
            Assert.Throws<System.FormatException>(() => Level.Parse("name: x\npar: 5\n####\n#PD#\n####\n"));
        }

        [Test]
        public void CourierFallsAndStandsOnTheFloor()
        {
            var sim = RunSteps(new Sim(Level.Parse(Room)), 30);
            Assert.IsTrue(sim.Grounded);
            Assert.AreEqual(4 * Level.Sub - Sim.BodyH, sim.Y, "feet rest on top of row 4");
        }

        [Test]
        public void FlipOnlyWorksWhenStanding()
        {
            var sim = new Sim(Level.Parse(Room));
            sim.Step(new Input(0, true)); // first step: still in the air after spawning
            Assert.AreEqual(0, sim.Flips);
            RunSteps(sim, 20);
            sim.Step(new Input(0, true));
            Assert.AreEqual(1, sim.Flips);
            Assert.AreEqual(-1, sim.GravityDir);
            sim.Step(new Input(0, true)); // in the air again, so ignored
            Assert.AreEqual(1, sim.Flips);
        }

        [Test]
        public void FlippedCourierLandsOnTheCeiling()
        {
            var sim = RunSteps(new Sim(Level.Parse(Room)), 20);
            sim.Step(new Input(0, true));
            RunSteps(sim, 60);
            Assert.IsTrue(sim.Grounded);
            Assert.AreEqual(1 * Level.Sub, sim.Y, "head rests under the ceiling row");
        }

        [Test]
        public void WallStopsRunning()
        {
            var sim = RunSteps(new Sim(Level.Parse(Room)), 120, move: -1);
            Assert.AreEqual(1 * Level.Sub, sim.X);
        }

        [Test]
        public void SpikesKillAndRespawnWithoutTheParcel()
        {
            var level = Level.Parse(Room);
            var sim = RunSteps(new Sim(level), 20, move: 1);   // walks over the parcel
            Assert.AreEqual(0, sim.Carrying);
            // stand under the spikes, then flip into them
            while (sim.X + Sim.BodyW / 2 < 4 * Level.Sub + Level.Sub) sim.Step(new Input(1, false));
            sim.Step(new Input(0, true));
            RunSteps(sim, 60);
            Assert.AreEqual(1, sim.Deaths);
            Assert.AreEqual(-1, sim.Carrying, "parcel goes back to its shelf");
            Assert.AreEqual(1, sim.GravityDir, "gravity resets on respawn");
            Assert.IsTrue(sim.Log.Any(e => e.ev == SimEvent.Died));
        }

        [Test]
        public void DeliveringTheLastParcelFinishesTheLevel()
        {
            var sim = RunSteps(new Sim(Level.Parse(Room)), 200, move: 1);
            Assert.IsTrue(sim.Finished);
            Assert.AreEqual(1, sim.DeliveredCount);
            Assert.AreEqual(3, sim.Stars());
            Assert.Greater(sim.Score(), 1000);
            int stepsAtFinish = sim.Steps;
            sim.Step(new Input(1, false));
            Assert.AreEqual(stepsAtFinish, sim.Steps, "the clock stops at the finish");
        }

        [Test]
        public void StarsAndScoreFollowTheRules()
        {
            var sim = RunSteps(new Sim(Level.Parse(Room)), 200, move: 1);
            Assert.AreEqual(3, sim.Stars());
            sim.Deaths = 1;
            Assert.AreEqual(2, sim.Stars());
            int expected = 1000 + (int)((10 - sim.Seconds) * 50) - 250;
            Assert.AreEqual(expected, sim.Score());
            sim.Steps = 11 * Sim.StepsPerSecond;
            Assert.AreEqual(1, sim.Stars(), "over par");
            Assert.AreEqual(0, new Sim(Level.Parse(Room)).Stars(), "not finished");
        }

        [Test]
        public void RouteTextRoundTrips()
        {
            var inputs = Route.Parse("R40 FN1 L12 FR3 N2 // a comment");
            Assert.AreEqual(40 + 1 + 12 + 3 + 2, inputs.Count);
            Assert.AreEqual("R40 FN1 L12 FR3 N2", Route.Format(inputs));
            Assert.Throws<System.FormatException>(() => Route.Parse("X5"));
        }

        [TestCaseSource(typeof(GameFiles), nameof(GameFiles.AllLevels))]
        public void ShippedLevelIsWellFormed(int index)
        {
            var level = GameFiles.Level(index);
            Assert.AreEqual(32, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.That(level.Parcels.Count, Is.GreaterThan(0));
            Assert.That(level.Drops.Count, Is.GreaterThan(0));
            for (int x = 0; x < level.Width; x++)
            {
                Assert.IsTrue(level.IsSolid(x, 0), "closed top");
                Assert.IsTrue(level.IsSolid(x, level.Height - 1), "closed bottom");
            }
        }

        [TestCaseSource(typeof(GameFiles), nameof(GameFiles.AllLevels))]
        public void ShippedRouteFinishesItsLevelWithinPar(int index)
        {
            var level = GameFiles.Level(index);
            var sim = Route.Replay(level, GameFiles.Route(index));
            Assert.IsTrue(sim.Finished, level.Name);
            Assert.AreEqual(0, sim.Deaths, level.Name);
            Assert.LessOrEqual(sim.Seconds, level.ParSeconds, level.Name);
            Assert.AreEqual(3, sim.Stars(), level.Name);
        }

        [TestCaseSource(typeof(GameFiles), nameof(GameFiles.AllLevels))]
        public void ReplayIsDeterministic(int index)
        {
            var level = GameFiles.Level(index);
            var route = GameFiles.Route(index);
            var a = Route.Replay(level, route);
            var b = Route.Replay(level, route);
            Assert.AreEqual((a.X, a.Y, a.Steps, a.Flips), (b.X, b.Y, b.Steps, b.Flips));
            CollectionAssert.AreEqual(a.Log, b.Log);
        }
    }
}
