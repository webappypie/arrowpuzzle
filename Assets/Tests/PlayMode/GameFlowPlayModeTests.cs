using System.Collections;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ArrowPuzzle.Tests.PlayMode
{
    public class GameFlowPlayModeTests
    {
        [UnityTest]
        public IEnumerator Boot_StartLevel_AndClearBoardThroughSession()
        {
            foreach (var existing in Object.FindObjectsByType<GameRootController>(FindObjectsSortMode.None)) Object.Destroy(existing.gameObject);
            yield return null;
            var go = new GameObject("GameRootTest");
            var root = go.AddComponent<GameRootController>();
            yield return null;
            Assert.AreEqual(AppScreen.Home, root.CurrentScreen);

            root.StartLevel(1);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(AppScreen.Game, root.CurrentScreen);
            Assert.AreEqual(root.MaxHeartsNow, root.Hearts);
            Assert.GreaterOrEqual(root.Hearts, GameRootController.BaseHearts);
            Assert.Greater(root.Board.ArrowsRemaining, 0);

            int guard = 200;
            while (!root.Session.IsComplete && guard-- > 0)
            {
                Assert.IsTrue(LayeredSolver.TryGetHint(root.Session.CurrentState, out int id));
                Assert.IsTrue(root.Session.TryMove(id).IsValid);
            }
            Assert.IsTrue(root.Session.IsComplete);
            Object.Destroy(go);
            yield return null;
        }
    }
}
