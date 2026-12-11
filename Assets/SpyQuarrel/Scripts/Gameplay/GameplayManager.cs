using System;
using Unity.Netcode;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Server-side entry point for the gameplay loop. Gameplay systems start and stop here on command
    /// (StartGameplay / StopGameplay) instead of in Awake, Start or OnNetworkSpawn, so a lobby can
    /// decide when a round begins. Other systems can hook OnGameplayStarted / OnGameplayStopped.
    /// </summary>
    public class GameplayManager : MonoBehaviour
    {
        public static GameplayManager Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        public bool IsRunning { get; private set; }

        public event Action OnGameplayStarted;
        public event Action OnGameplayStopped;

        [Header("Refs")]
        [SerializeField] private NpcSpawner _npcSpawner;

        [Header("Testing")]
        [Tooltip("Skip the lobby and start gameplay as soon as the server starts. Normally the host starts it from the lobby (GameNetworkManager.StartGame).")]
        [SerializeField] private bool _startWhenServerStarts = false;

        private static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("[GameplayManager] More than one GameplayManager in the scene.", this);
                return;
            }

            Instance = this;

            if (_npcSpawner == null)
            {
                _npcSpawner = GetComponent<NpcSpawner>();
            }

            if (_npcSpawner == null)
            {
                _npcSpawner = FindFirstObjectByType<NpcSpawner>();
            }
        }

        private void Start()
        {
            if (NetworkManager.Singleton == null)
            {
                Debug.LogError("[GameplayManager] No NetworkManager in the scene.", this);
                return;
            }

            NetworkManager.Singleton.OnServerStopped += OnServerStopped;

            if (_startWhenServerStarts)
            {
                NetworkManager.Singleton.OnServerStarted += OnServerStarted;

                // Host may already be running if this object was enabled late
                if (NetworkManager.Singleton.IsServer && NetworkManager.Singleton.IsListening)
                {
                    OnServerStarted();
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (NetworkManager.Singleton == null)return;

            NetworkManager.Singleton.OnServerStarted -= OnServerStarted;
            NetworkManager.Singleton.OnServerStopped -= OnServerStopped;
        }

        private void OnServerStarted()
        {
            StartGameplay();
        }

        private void OnServerStopped(bool wasHost)
        {
            // The network has already despawned everything, just reset our state
            if (_npcSpawner != null)
            {
                _npcSpawner.OnNpcSpawned -= OnNpcSpawned;
                _npcSpawner.ClearSpawned();
            }

            if (PatrolManager.HasInstance)
            {
                PatrolManager.Instance.ClearOccupancy();
            }

            if (!IsRunning)return;

            IsRunning = false;
            OnGameplayStopped?.Invoke();
        }

        /// <summary>
        /// Server only. Spawns the NPC crowd and sends every NPC (spawned and in-scene) onto a patrol route.
        /// </summary>
        public void StartGameplay()
        {
            if (!IsServer)
            {
                Debug.LogWarning("[GameplayManager] Only the server can start gameplay.", this);
                return;
            }

            if (IsRunning)return;

            IsRunning = true;
            Debug.Log("[GameplayManager] Starting gameplay");

            if (PatrolManager.HasInstance)
            {
                PatrolManager.Instance.RefreshRoutes();
                PatrolManager.Instance.ClearOccupancy();
            }

            if (_npcSpawner != null)
            {
                _npcSpawner.SpawnNpcs();
            }
            else
            {
                Debug.LogWarning("[GameplayManager] No NpcSpawner assigned, only in-scene NPCs will patrol.", this);
            }

            foreach (var npc in FindObjectsByType<NPCharacter>(FindObjectsSortMode.None))
            {
                if (!npc.IsSpawned)continue;

                npc.BeginPatrol();
            }

            // NPCs spawned later while gameplay is running patrol straight away
            if (_npcSpawner != null)
            {
                _npcSpawner.OnNpcSpawned += OnNpcSpawned;
            }

            OnGameplayStarted?.Invoke();
        }

        /// <summary>
        /// Server only. Stops NPC patrols and despawns the spawned NPC crowd.
        /// </summary>
        public void StopGameplay()
        {
            if (!IsServer)
            {
                Debug.LogWarning("[GameplayManager] Only the server can stop gameplay.", this);
                return;
            }

            if (!IsRunning)return;

            IsRunning = false;
            Debug.Log("[GameplayManager] Stopping gameplay");

            if (_npcSpawner != null)
            {
                _npcSpawner.OnNpcSpawned -= OnNpcSpawned;
            }

            foreach (var npc in FindObjectsByType<NPCharacter>(FindObjectsSortMode.None))
            {
                if (!npc.IsSpawned)continue;

                npc.EndPatrol();
            }

            if (_npcSpawner != null)
            {
                _npcSpawner.DespawnNpcs();
            }

            if (PatrolManager.HasInstance)
            {
                PatrolManager.Instance.ClearOccupancy();
            }

            OnGameplayStopped?.Invoke();
        }

        private void OnNpcSpawned(NPCharacter npc)
        {
            if (!IsRunning)return;

            npc.BeginPatrol();
        }
    }
}
