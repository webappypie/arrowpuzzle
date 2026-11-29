using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Ensures the Phase 1 prototype board spawns automatically when entering Play Mode
    /// if no PrototypeBoardController is placed in the active scene.
    /// </summary>
    public static class PrototypeBootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsurePrototypeController()
        {
            if (Object.FindFirstObjectByType<PrototypeBoardController>() != null)
            {
                return;
            }

            var go = new GameObject("PrototypeBoardController");
            go.AddComponent<PrototypeBoardController>();
        }
    }
}
