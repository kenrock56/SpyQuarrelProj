using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Spawns the crowd of networked NPCs on command (server only). Nothing happens on its own:
    /// GameplayManager (or a future lobby) calls SpawnNpcs / DespawnNpcs.
    /// Each NPC gets an identity no other NPC is using (in-scene NPCs included) and is
    /// placed on a patrol route point, ready to be told to BeginPatrol.
    /// </summary>
    public class NpcSpawner : MonoBehaviour
    {
        [Header("Spawning")]
        [SerializeField] private GameObject _npcPrefab;
        [SerializeField, Min(0)] private int _npcCount = 11;

        [Header("Placement")]
        [Tooltip("How many patrol points apart NPCs sharing a route are placed")]
        [SerializeField, Min(1)] private int _sharedRoutePointGap = 3;

        public event Action<NPCharacter> OnNpcSpawned;

        public IReadOnlyList<NPCharacter> SpawnedNpcs => _spawnedNpcs;
        public bool HasSpawned => _spawnedNpcs.Count > 0;

        private readonly List<NPCharacter> _spawnedNpcs = new List<NPCharacter>();

        private static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        public void SpawnNpcs()
        {
            SpawnNpcs(_npcCount);
        }

        public void SpawnNpcs(int count)
        {
            if (!IsServer)
            {
                Debug.LogWarning("[NpcSpawner] Only the server can spawn NPCs.", this);
                return;
            }

            if (_npcPrefab == null)
            {
                Debug.LogError("[NpcSpawner] NPC prefab is not assigned.", this);
                return;
            }

            if (!_npcPrefab.TryGetComponent(out NPCharacter _) || !_npcPrefab.TryGetComponent(out NetworkObject _))
            {
                Debug.LogError($"[NpcSpawner] '{_npcPrefab.name}' needs an NPCharacter and a NetworkObject on its root.", this);
                return;
            }

            var identities = GetIdentities(count);
            var spawnPoints = GetSpawnPoints(count);

            for (int i = 0; i < count; i++)
            {
                SpawnNpc(identities[i], spawnPoints[i]);
            }

            Debug.Log($"[NpcSpawner] Spawned {count} NPCs: {string.Join(", ", identities)}");
        }

        public void DespawnNpcs()
        {
            if (!IsServer)
            {
                _spawnedNpcs.Clear();
                return;
            }

            foreach (var npc in _spawnedNpcs)
            {
                if (npc == null)continue;
                if (!npc.NetworkObject.IsSpawned)continue;

                npc.NetworkObject.Despawn(true);
            }

            _spawnedNpcs.Clear();
        }

        /// <summary>
        /// Forget spawned NPCs without despawning (the network already cleaned them up, e.g. on shutdown).
        /// </summary>
        public void ClearSpawned()
        {
            _spawnedNpcs.Clear();
        }

        private void SpawnNpc(NpcType identity, Vector3 position)
        {
            var instance = Instantiate(_npcPrefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            instance.name = $"{_npcPrefab.name} {identity}";

            var npc = instance.GetComponent<NPCharacter>();

            // Set before Spawn so the server sends the right identity in the spawn message
            npc.SetAppearance(identity);

            instance.GetComponent<NetworkObject>().Spawn(true);

            _spawnedNpcs.Add(npc);
            OnNpcSpawned?.Invoke(npc);
        }

        private List<NpcType> GetIdentities(int count)
        {
            var allTypes = ((NpcType[])Enum.GetValues(typeof(NpcType))).ToList();

            // Identities already taken by NPCs in the scene (placed or spawned earlier)
            var usedTypes = FindObjectsByType<NPCharacter>(FindObjectsSortMode.None)
                .Where(npc => npc.IdentityProvider != null)
                .Select(npc => npc.IdentityProvider.NpcIdentityType)
                .ToHashSet();

            var freeTypes = Shuffle(allTypes.Where(type => !usedTypes.Contains(type)).ToList());

            if (freeTypes.Count < count)
            {
                Debug.LogWarning($"[NpcSpawner] Only {freeTypes.Count} unused identities for {count} NPCs, some will repeat.", this);
            }

            var identities = new List<NpcType>(count);
            var pool = freeTypes.Count > 0 ? freeTypes : Shuffle(allTypes);

            for (int i = 0; i < count; i++)
            {
                identities.Add(pool[i % pool.Count]);
            }

            return identities;
        }

        private List<Vector3> GetSpawnPoints(int count)
        {
            var positions = new List<Vector3>(count);

            var routes = PatrolManager.HasInstance
                ? PatrolManager.Instance.Routes.ToList()
                : FindObjectsByType<PatrolRoute>(FindObjectsSortMode.None).OrderBy(route => route.name).ToList();

            routes = Shuffle(routes.Where(route => route.PatrolPoints != null && route.PatrolPoints.Length > 0).ToList());

            if (routes.Count == 0)
            {
                Debug.LogWarning("[NpcSpawner] No patrol routes found, NPCs will spawn at the spawner.", this);

                for (int i = 0; i < count; i++)
                {
                    positions.Add(transform.position);
                }

                return positions;
            }

            // Each route gets a random first point, NPCs that share it start a few points further along
            var routeStartIndex = routes.ToDictionary(route => route, route => Random.Range(0, route.PatrolPoints.Length));

            for (int i = 0; i < count; i++)
            {
                var route = routes[i % routes.Count];
                var points = route.PatrolPoints.Where(point => point != null).ToArray();

                int pointIndex = routeStartIndex[route] + (i / routes.Count) * _sharedRoutePointGap;
                positions.Add(points[pointIndex % points.Length].transform.position);
            }

            return positions;
        }

        private static List<T> Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int swapIndex = Random.Range(0, i + 1);
                (list[i], list[swapIndex]) = (list[swapIndex], list[i]);
            }

            return list;
        }
    }
}
