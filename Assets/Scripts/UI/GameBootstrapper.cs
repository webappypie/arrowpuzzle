using UnityEngine;

namespace ArrowPuzzle.UI
{
    public static class GameBootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureGameRoot()
        {
            if (Object.FindFirstObjectByType<GameRootController>() != null)
            {
                return;
            }

            var go = new GameObject("GameRoot");
            go.AddComponent<GameRootController>();
        }
    }
}
