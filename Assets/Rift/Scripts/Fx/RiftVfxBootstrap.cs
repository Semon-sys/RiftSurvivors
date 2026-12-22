using RiftSurvivors.Gameplay;
using RiftSurvivors.World;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Runtime glue that attaches VFX components without editing gameplay files: the warrior
    /// director on the player and a charge binder on every charge shrine. Survives scene loads and
    /// rescans once a second (procedural worlds spawn shrines over time).
    /// </summary>
    public sealed class RiftVfxBootstrap : MonoBehaviour
    {
        float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("RiftVfxBootstrap");
            DontDestroyOnLoad(go);
            go.AddComponent<RiftVfxBootstrap>();
        }

        void Update()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + 1f;

            GameDirector director = GameDirector.I;
            if (director != null && director.Player != null
                && director.Player.GetComponent<WarriorVfxDirector>() == null)
                director.Player.gameObject.AddComponent<WarriorVfxDirector>();

            ChargeShrine[] shrines = FindObjectsByType<ChargeShrine>(FindObjectsInactive.Exclude);
            for (int i = 0; i < shrines.Length; i++)
                if (shrines[i] != null && shrines[i].GetComponent<ShrineVfxBinder>() == null)
                    ShrineVfxBinder.Attach(shrines[i]);
        }
    }
}
