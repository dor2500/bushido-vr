using UnityEngine;

namespace Bushido
{
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            // The test runner loads its own scenes
            if (Object.FindAnyObjectByType<BootstrapMarker>() == null) return;
            PlayerRig.Create();
            new GameObject("CutSystem").AddComponent<CutSystem>();
            EffectsDirector.Create();
            AudioDirector.Create();
            UIDirector.Create();
            GameDirector.Create();
        }
    }
}
