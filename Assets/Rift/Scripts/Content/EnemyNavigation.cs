using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace RiftSurvivors.Content
{
    /// <summary>
    /// Runtime Recast/Detour navigation for the big enemies only (elites, wardens,
    /// golems). The C++ sources vendored under Tools/ThirdParty/recastnavigation are
    /// the library Unity's own NavMesh is built on; this class drives the Unity
    /// runtime API (NavMeshBuilder) that wraps them.
    ///
    /// A local NavMesh patch is baked asynchronously around the player, so the
    /// procedurally generated stage never needs a pre-baked asset and the bake cost
    /// is bounded. Trash enemies never get an agent - the horde stays on the cheap
    /// direct chase - so at most a handful of agents path at once.
    /// </summary>
    public static class EnemyNavigation
    {
        // One local patch around the player is enough for agents that chase the player.
        const float PatchRadius = 60f;
        const float RebuildDistance = 30f;
        const float RebuildInterval = 90f;

        static NavMeshData _data;
        static NavMeshDataInstance _instance;
        static AsyncOperation _bake;
        static EnemyNavigationHost _host;
        static Vector3 _bakedCenter;
        static float _lastBakeTime;
        static bool _hasPatch;

        /// <summary>True once a baked patch is queryable.</summary>
        public static bool HasPatch => _hasPatch;

        /// <summary>Keeps the local patch near <paramref name="center"/>; rebakes when it drifted or aged.</summary>
        public static void EnsurePatch(Vector3 center)
        {
            if (!Application.isPlaying) return;
            if (_bake != null) return; // one bake at a time; the host clears it when published
            bool fresh = _hasPatch
                && (center - _bakedCenter).sqrMagnitude < RebuildDistance * RebuildDistance
                && Time.time - _lastBakeTime < RebuildInterval;
            if (fresh) return;
            StartBake(center);
        }

        static void StartBake(Vector3 center)
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            Bounds bounds = new Bounds(center, new Vector3(PatchRadius * 2f, 80f, PatchRadius * 2f));
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);

            // Moving bodies (the horde, the player, projectiles) must not be carved into
            // the patch as obstacles. Static terrain/props have no Rigidbody.
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                Component source = sources[i].component;
                if (source != null && source.GetComponentInParent<Rigidbody>() != null) sources.RemoveAt(i);
            }
            if (sources.Count == 0) return;

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.5f;
            settings.agentHeight = 2f;
            settings.agentClimb = 0.6f;
            settings.agentSlope = 45f;
            settings.minRegionArea = 4f;

            var bakeData = new NavMeshData(0);
            _bake = NavMeshBuilder.UpdateNavMeshDataAsync(bakeData, settings, sources, bounds);
            _data = bakeData;
            _bakedCenter = center;
            _lastBakeTime = Time.time;
            EnsureHost();
        }

        /// <summary>Called by the host each frame: publishes a finished bake.</summary>
        internal static void TickBake()
        {
            if (_bake == null || !_bake.isDone) return;
            _bake = null;
            if (_instance.valid) _instance.Remove();
            _instance = NavMesh.AddNavMeshData(_data);
            _hasPatch = _instance.valid;
        }

        static void EnsureHost()
        {
            if (_host != null) return;
            var go = new GameObject("EnemyNavigationHost") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            _host = go.AddComponent<EnemyNavigationHost>();
        }

        /// <summary>
        /// Attaches (or reuses) a NavMeshAgent for one big enemy. Returns null while
        /// no patch covers the enemy - the caller keeps its direct chase in that case.
        /// The agent computes a path but never moves the transform: the enemy's
        /// Rigidbody steering reads <c>desiredVelocity</c> instead, so knockback,
        /// hops and root effects keep working.
        /// </summary>
        public static NavMeshAgent TryAttach(GameObject go, Transform target, float radius, float speed, float turnSpeed)
        {
            if (!Application.isPlaying || go == null || target == null) return null;
            EnsurePatch(target.position);
            if (!_hasPatch) return null;
            if (!NavMesh.SamplePosition(go.transform.position, out NavMeshHit hit, 6f, NavMesh.AllAreas)) return null;

            NavMeshAgent agent = go.GetComponent<NavMeshAgent>();
            if (agent == null) agent = go.AddComponent<NavMeshAgent>();
            agent.radius = Mathf.Max(0.2f, radius);
            agent.height = 2f;
            agent.speed = speed;
            agent.acceleration = turnSpeed;
            agent.angularSpeed = 720f;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.enabled = true;
            agent.Warp(hit.position);
            if (agent.isOnNavMesh) return agent;
            agent.enabled = false;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay()
        {
            // Domain reload can be disabled in the editor: never leak a patch across runs.
            if (_instance.valid) _instance.Remove();
            _instance = default;
            _data = null;
            _bake = null;
            _host = null;
            _hasPatch = false;
            _bakedCenter = Vector3.zero;
            _lastBakeTime = 0f;
        }
    }

    /// <summary>Hidden driver that finalizes the asynchronous NavMesh bake.</summary>
    public sealed class EnemyNavigationHost : MonoBehaviour
    {
        void Update() => EnemyNavigation.TickBake();
    }
}
