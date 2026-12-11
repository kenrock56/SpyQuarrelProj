using System;
using System.Linq;
using AutoSingleton;
using SpyQuarrelProject;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    [Singleton]
    public class GameNetworkManager : NetworkBehaviour
    {
        public static GameNetworkManager Instance => Singleton<GameNetworkManager>.Instance;
        public static bool HasInstance => Singleton<GameNetworkManager>.HasInstance;

        public Action OnSuccessfulSpawn
        {
            get => _onSuccessfulSpawn;
            set => _onSuccessfulSpawn = value;
        }

        private Action _onSuccessfulSpawn;

        public Player LocalPlayer { get; private set; }

        public GameState CurrentGameState => _gameState.Value;
        public bool IsGameRunning => _gameState.Value == GameState.Playing;
        public int ConnectedPlayers => _connectedPlayers.Value;

        // 1v1: the host picks a role in the lobby, the other player is always the opposite
        public PlayerRole HostRole => _hostRole.Value;
        public PlayerRole LocalRole => IsHost ? HostRole : GetOppositeRole(HostRole);

        public event Action<GameState> OnGameStateChanged;
        public event Action<int> OnConnectedPlayersChanged;
        public event Action<PlayerRole> OnHostRoleChanged;

        private readonly NetworkVariable<GameState> _gameState = new NetworkVariable<GameState>(GameState.Lobby, readPerm: NetworkVariableReadPermission.Everyone, writePerm: NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _connectedPlayers = new NetworkVariable<int>(0, readPerm: NetworkVariableReadPermission.Everyone, writePerm: NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<PlayerRole> _hostRole = new NetworkVariable<PlayerRole>(PlayerRole.Sniper, readPerm: NetworkVariableReadPermission.Everyone, writePerm: NetworkVariableWritePermission.Server);

        public override void OnNetworkSpawn()
        {
            _gameState.OnValueChanged += OnGameStateValueChanged;
            _connectedPlayers.OnValueChanged += OnConnectedPlayersValueChanged;
            _hostRole.OnValueChanged += OnHostRoleValueChanged;

            base.OnNetworkSpawn();

            if (IsServer)
            {
                // Every new session starts in the lobby, this object lives across sessions
                _gameState.Value = GameState.Lobby;

                if (_hostRole.Value == PlayerRole.None)
                {
                    _hostRole.Value = PlayerRole.Sniper;
                }

                NetworkManager.OnConnectionEvent += OnServerConnectionEvent;
                UpdateConnectedPlayers();
            }

            // UI that opened before this spawned catches up here
            OnGameStateChanged?.Invoke(_gameState.Value);
            OnConnectedPlayersChanged?.Invoke(_connectedPlayers.Value);
            OnHostRoleChanged?.Invoke(_hostRole.Value);
        }

        public override void OnNetworkDespawn()
        {
            _gameState.OnValueChanged -= OnGameStateValueChanged;
            _connectedPlayers.OnValueChanged -= OnConnectedPlayersValueChanged;
            _hostRole.OnValueChanged -= OnHostRoleValueChanged;

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnConnectionEvent -= OnServerConnectionEvent;
            }

            base.OnNetworkDespawn();
        }

        #region Game State

        /// <summary>
        /// Host only. Leaves the lobby and starts gameplay (NPCs spawn, players can pick a role).
        /// </summary>
        public void StartGame()
        {
            if (!IsSpawned || !IsHost)
            {
                Debug.LogWarning("Cannot start game. Only the host can start the game.");
                return;
            }

            if (_gameState.Value != GameState.Lobby)return;

            if (!GameplayManager.HasInstance)
            {
                Debug.LogError("Cannot start game. No GameplayManager in the scene.");
                return;
            }

            Debug.Log($"Host started the game as {HostRole}");

            _gameState.Value = GameState.Playing;
            GameplayManager.Instance.StartGameplay();

            // Roles were picked in the lobby, spawn everyone straight in
            foreach (var clientId in NetworkManager.ConnectedClientsIds.ToList())
            {
                SpawnPlayer(clientId, GetRoleForClient(clientId));
            }
        }

        /// <summary>
        /// Host only, in the lobby. The other player becomes the opposite role.
        /// </summary>
        public void SetHostRole(PlayerRole role)
        {
            if (!IsSpawned || !IsHost)
            {
                Debug.LogWarning("Cannot change role. Only the host can pick roles.");
                return;
            }

            if (_gameState.Value != GameState.Lobby)return;
            if (role == PlayerRole.None)return;

            _hostRole.Value = role;
        }

        public void ToggleHostRole()
        {
            SetHostRole(GetOppositeRole(HostRole));
        }

        public PlayerRole GetRoleForClient(ulong clientId)
        {
            return clientId == NetworkManager.ServerClientId ? HostRole : GetOppositeRole(HostRole);
        }

        public static PlayerRole GetOppositeRole(PlayerRole role)
        {
            return role == PlayerRole.Sniper ? PlayerRole.Spy : PlayerRole.Sniper;
        }

        private void OnHostRoleValueChanged(PlayerRole previousValue, PlayerRole newValue)
        {
            OnHostRoleChanged?.Invoke(newValue);
        }

        /// <summary>
        /// Host only. Stops gameplay and goes back to the lobby state.
        /// </summary>
        public void ReturnToLobby()
        {
            if (!IsSpawned || !IsHost)return;
            if (_gameState.Value == GameState.Lobby)return;

            if (GameplayManager.HasInstance)
            {
                GameplayManager.Instance.StopGameplay();
            }

            _gameState.Value = GameState.Lobby;
        }

        private void OnGameStateValueChanged(GameState previousValue, GameState newValue)
        {
            OnGameStateChanged?.Invoke(newValue);
        }

        private void OnConnectedPlayersValueChanged(int previousValue, int newValue)
        {
            OnConnectedPlayersChanged?.Invoke(newValue);
        }

        private void OnServerConnectionEvent(NetworkManager networkManager, ConnectionEventData eventData)
        {
            if (eventData.EventType != ConnectionEvent.ClientConnected && eventData.EventType != ConnectionEvent.ClientDisconnected)
                return;

            UpdateConnectedPlayers(eventData.EventType == ConnectionEvent.ClientDisconnected ? eventData.ClientId : (ulong?)null);

            // Joined after the host started, spawn them as the opposite of the host
            if (eventData.EventType == ConnectionEvent.ClientConnected && IsGameRunning)
            {
                SpawnPlayer(eventData.ClientId, GetRoleForClient(eventData.ClientId));
            }
        }

        private void UpdateConnectedPlayers(ulong? leavingClientId = null)
        {
            if(!IsServer)return;

            // A disconnecting client may still be in the list while its event runs
            _connectedPlayers.Value = NetworkManager.ConnectedClientsIds.Count(id => id != leavingClientId);
        }

        #endregion

        public void RegisterLocalPlayer(Player player)
        {
            LocalPlayer = player;
            Debug.Log($"LocalPlayer: {player.name}");
        }

        public void SpawnAsRole(PlayerRole role)
        {
            if (NetworkManager.Singleton == null)
            {
                Debug.LogError("Cannot spawn player. NetworkManager.Singleton is null.");
                return;
            }

            if (!NetworkManager.Singleton.IsListening)
            {
                Debug.LogError("Cannot spawn player. NetworkManager is not running.");
                return;
            }

            if (!IsSpawned)
            {
                Debug.LogError("Cannot spawn player. GameNetworkManager NetworkObject is not spawned.");
                return;
            }

            if (IsServer)
            {
                SpawnPlayer(NetworkManager.Singleton.LocalClientId, role);
                return;
            }

            RequestSpawnAsRoleRpc(role);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSpawnAsRoleRpc(PlayerRole role, RpcParams rpcParams = default)
        {
            ulong senderClientId = rpcParams.Receive.SenderClientId;
            SpawnPlayer(senderClientId, role);
        }

        private void SpawnPlayer(ulong clientId, PlayerRole role)
        {
            if (!IsServer)
            {
                Debug.LogError("Cannot spawn player. Only the server/host can spawn NetworkObjects.");
                return;
            }

            Player prefab = PlayerPrefabDictionary.Instance.GetValue(role);

            if (prefab == null)
            {
                Debug.LogError($"No player prefab found for role: {role}");
                return;
            }

            NetworkObject networkObjectPrefab = prefab.GetComponent<NetworkObject>();

            if (networkObjectPrefab == null)
            {
                Debug.LogError($"Player prefab '{prefab.name}' does not have a NetworkObject on the same GameObject.");
                return;
            }

            if (_gameState.Value != GameState.Playing)
            {
                Debug.LogWarning($"Cannot spawn player {clientId}. The host hasn't started the game yet.");
                return;
            }

            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            {
                Debug.LogError($"Cannot spawn player. Client {clientId} is not connected.");
                return;
            }

            if (client.PlayerObject != null && client.PlayerObject.IsSpawned)
                client.PlayerObject.Despawn(true);

            Vector3 spawnPosition = GetRoleSpawn(role);

            Player playerInstance = Instantiate(prefab, spawnPosition, Quaternion.identity);

            playerInstance.InitializeSpawnPosition(spawnPosition);

            NetworkObject spawnedNetworkObject = playerInstance.GetComponent<NetworkObject>();

            if (spawnedNetworkObject == null)
            {
                Debug.LogError($"Spawned player '{playerInstance.name}' does not have a NetworkObject.");
                Destroy(playerInstance.gameObject);
                return;
            }

            spawnedNetworkObject.SpawnAsPlayerObject(clientId, true);

            // if (clientId == NetworkManager.Singleton.LocalClientId)
            //     LocalPlayer = playerInstance;

            RpcParams playerTarget = RpcTarget.Single(clientId, RpcTargetUse.Temp);
            InvokeSuccessfulSpawnRpc(playerTarget);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastMessageRpc(FixedString64Bytes message, RpcParams rpcParams = default
        )
        {
            Debug.Log(message);
        }

        private Vector3 GetRoleSpawn(PlayerRole role)
        {
            var spawnPoints = FindObjectsByType<PlayerSpawnPoint>
                (
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None
                )
                .Where(spawn => spawn.SpawnRole == role)
                .ToList();

            if (spawnPoints.Count == 0)
            {
                Debug.LogError($"No spawn points found for role: {role}");
                return Vector3.zero;
            }

            int index = UnityEngine.Random.Range(0, spawnPoints.Count);
            return spawnPoints[index].transform.position;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void InvokeSuccessfulSpawnRpc(RpcParams rpcParams = default)
        {
            _onSuccessfulSpawn?.Invoke();
        }

        public void RequestTeleport(Vector3 position)
        {
            if (LocalPlayer != null && LocalPlayer is SniperCharacter)
            {
                LocalPlayer.Teleport(position);
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestDamageRpc(NetworkObjectReference reference, float damage, RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            var networkObject = NetworkManager.Singleton.SpawnManager.SpawnedObjects[reference.NetworkObjectId];

            if (networkObject == null)
            {
                Debug.LogError($"Cannot get player. Player {reference.NetworkObjectId} is not connected.");
                return;
            }

            Debug.Log($"Player {reference.NetworkObjectId} found");


            var healthComponent =
                networkObject.transform.root.GetComponentsInChildren<NetworkHealthComponent>().First();

            if (healthComponent == null)
            {
                Debug.LogError($"Cannot get player. HealthComponent is null.");
                return;
            }

            healthComponent.BroadcastDamageRpc(damage);

        }
    }


}