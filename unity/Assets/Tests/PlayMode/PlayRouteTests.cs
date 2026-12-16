using System.Collections;
using GravityCourier.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GravityCourier.Tests
{
    /// <summary>Plays the solver's route for each level inside the running Unity game and checks it gets delivered.</summary>
    public class PlayRouteTests
    {
        static IEnumerable Levels()
        {
            for (int i = 0; i < GameMain.LevelCount; i++) yield return i;
        }

        [UnityTest]
        public IEnumerator WatchedRouteDeliversEveryParcel([ValueSource(nameof(Levels))] int index)
        {
            var game = Object.FindFirstObjectByType<GameMain>();
            if (game == null) game = new GameObject("Gravity Courier").AddComponent<GameMain>();
            Time.timeScale = 4f;
            game.StartLevel(index, true);
            float limit = Time.realtimeSinceStartup + 60f;
            while (game.CurrentMode == GameMain.Mode.Watching && Time.realtimeSinceStartup < limit)
                yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(GameMain.Mode.LevelDone, game.CurrentMode);
            Assert.IsTrue(game.CurrentSim.Finished);
            Assert.AreEqual(0, game.CurrentSim.Deaths);
        }
    }
}
