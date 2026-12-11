using System;
using System.Linq;
using System.Threading.Tasks;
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
        
        //bool getter for an active game
        public bool IsGameRunning => _gameState.Value is GameState.Countdown or GameState.Hiding or GameState.Playing;
        public int ConnectedPlayers => _connectedPlayers.Value;
        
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
            _winner.OnValueChanged += OnWinnerValueChanged;
            _hostRole.OnValueChanged += OnHostRoleValueChanged;

            base.OnNetworkSpawn();

            if (IsServer)
            {
                //All games start in the lobby, for now
                _gameState.Value = GameState.Lobby;

                if (_hostRole.Value == PlayerRole.None)
                {
                    _hostRole.Value = PlayerRole.Sniper;
                }

                NetworkManager.OnConnectionEvent += OnServerConnectionEvent;
                UpdateConnectedPlayers();
            }

            // Update UI to show correct pages
            OnGameStateChanged?.Invoke(_gameState.Value);
            //Update player count in lobby UI
            OnConnectedPlayersChanged?.Invoke(_connectedPlayers.Value);
            
            //Update Role for future game
            OnHostRoleChanged?.Invoke(_hostRole.Value);
        }

        public override void OnNetworkDespawn()
        {
            _gameState.OnValueChanged -= OnGameStateValueChanged;
            _connectedPlayers.OnValueChanged -= OnConnectedPlayersValueChanged;
            _winner.OnValueChanged -= OnWinnerValueChanged;
            _hostRole.OnValueChanged -= OnHostRoleValueChanged;

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnConnectionEvent -= OnServerConnectionEvent;
            }

            base.OnNetworkDespawn();
        }

        #region Leaving

        private bool _isLeaving;

        /// <summary>
        /// Leaves the current session
        /// </summary>
        public async Task LeaveGame()
        {
            if(_isLeaving)return;

            _isLeaving = true;

            try
            {
                if (SessionManager.HasInstance && SessionManager.Instance.CurrentSession != null)
                {
                    await SessionManager.Instance.LeaveSession();
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }

                _isLeaving = false;
            }
        }

        /// <summary>
        /// Shuts the game down, kicks the remaining players back to the games main menu.
        /// </summary>
        public async Task EndGame()
        {
            if (!IsHost)
            {
                Debug.LogWarning("Cannot end game. Only the host can end the game.");
                return;
            }

            Debug.Log("Host ended the game");

            await LeaveGame();
        }

        #endregion

        #region Match
        

        [Header("Match Timers")]
        [Tooltip("Time in seconds that both players have to wait in the level before the match starts")]
        [SerializeField] private float _countdownDuration = 5f;
        [Tooltip("Time in seconds the Spy can move while the Sniper is blind")] // this should allow the spy to have the time to blend in with patrolling npcs
        [SerializeField] private float _hidingDuration = 15f;

        public PlayerRole Winner => _winner.Value;

        //Bool check to block current sniper inputs and actions meaning 
        // the Sniper can only see and shoot once the hiding phase is over
        public bool IsMatchLive => _gameState.Value == GameState.Playing;
        public bool IsSniperBlind => _gameState.Value is GameState.Countdown or GameState.Hiding;

        public double PhaseTimeRemaining
        {
            get
            {
                if (!IsSpawned || !IsTimedPhase)return 0;

                return Math.Max(0, _phaseEndTime.Value - NetworkManager.ServerTime.Time);
            }
        }

        
        public event Action<PlayerRole> OnWinnerChanged;

        private bool IsTimedPhase => _gameState.Value is GameState.Countdown or GameState.Hiding;

        private readonly NetworkVariable<double> _phaseEndTime = new NetworkVariable<double>(0, readPerm: NetworkVariableReadPermission.Everyone, writePerm: NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<PlayerRole> _winner = new NetworkVariable<PlayerRole>(PlayerRole.None, readPerm: NetworkVariableReadPermission.Everyone, writePerm: NetworkVariableWritePermission.Server);

        private void Update()
        {
            if(!IsSpawned || !IsServer)return;
            if(!IsTimedPhase)return;
            if(NetworkManager.ServerTime.Time < _phaseEndTime.Value)return;

            UpdateGame();
        }

        private void UpdateGame()
        {
            switch (_gameState.Value)
            {
                case GameState.Countdown:
                    if (GameplayManager.HasInstance)
                    {
                        //Spawn both players into the scene and begin the setup and countdowns
                        GameplayManager.Instance.StartGameplay();
                    }

                    SetPhase(GameState.Hiding, _hidingDuration);
                    break;

                case GameState.Hiding:
                    SetPhase(GameState.Playing, 0f);
                    break;
            }
        }

        private void SetPhase(GameState state, float duration)
        {
            if(!IsServer)return;

            //Set the end time first so anything reacting to the state change reads the new timer
            _phaseEndTime.Value = NetworkManager.ServerTime.Time + duration;
            _gameState.Value = state;

            Debug.Log($"Match phase: {state} ({duration}s)");
        }

        //Server only, ends the match and shows everyone the result screen
        public void EndMatch(PlayerRole winner)
        {
            if(!IsServer || !IsGameRunning)return;

            Debug.Log($"Match over, {winner} wins");

            _winner.Value = winner;
            SetPhase(GameState.Ended, 0f);
        }

        //Server only, sniper used their last bullet so the spy wins
        public void OnSniperOutOfAmmo()
        {
            //A killing last shot has already ended the match as a sniper win
            if(!IsServer || !IsGameRunning)return;

            EndMatch(PlayerRole.Spy);
        }

        private void OnWinnerValueChanged(PlayerRole previousValue, PlayerRole newValue)
        {
            OnWinnerChanged?.Invoke(newValue);
        }

        #endregion

        #region Game State

        //Host only, leaves the lobby and starts the match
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

            _winner.Value = PlayerRole.None;
            SetPhase(GameState.Countdown, _countdownDuration);

            //Roles were picked in the lobby, spawn everyone straight in
            //NPCs and the rest of gameplay start when the countdown ends
            foreach (var clientId in NetworkManager.ConnectedClientsIds.ToList())
            {
                SpawnPlayer(clientId, GetRoleForClient(clientId));
            }
        }

        //Host only, in the lobby, the other player becomes the opposite role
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

        //Host only, stops gameplay, removes the players and sends everyone back to the lobby
        public void ReturnToLobby()
        {
            if (!IsSpawned || !IsHost)return;
            if (_gameState.Value == GameState.Lobby)return;

            Debug.Log("Host returned everyone to the lobby");

            if (GameplayManager.HasInstance)
            {
                GameplayManager.Instance.StopGameplay();
            }

            DespawnPlayers();

            _winner.Value = PlayerRole.None;
            _phaseEndTime.Value = 0;
            _gameState.Value = GameState.Lobby;
        }

        //Server only, removes every player character, new ones spawn next match
        private void DespawnPlayers()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var playerObject = client.PlayerObject;

                if(playerObject == null || !playerObject.IsSpawned)continue;

                playerObject.Despawn(true);
            }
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

            //Joined after the host started, spawn them as the opposite role
            if (eventData.EventType == ConnectionEvent.ClientConnected && IsGameRunning)
            {
                SpawnPlayer(eventData.ClientId, GetRoleForClient(eventData.ClientId));
            }
        }

        private void UpdateConnectedPlayers(ulong? leavingClientId = null)
        {
            if(!IsServer)return;

            //A disconnecting client may still be in the list while its event runs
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

            if (!IsGameRunning)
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
            DamageTargetServer(reference, damage);
        }

        //Server only, damages the target on the server first so death checks happen straight away
        public bool DamageTargetServer(NetworkObjectReference reference, float damage)
        {
            if (!IsServer) return false;

            if (!reference.TryGet(out NetworkObject networkObject))
            {
                Debug.LogError($"Cannot damage {reference.NetworkObjectId}, it isn't spawned.");
                return false;
            }

            var healthComponent = networkObject.transform.root.GetComponentInChildren<NetworkHealthComponent>();

            if (healthComponent == null)
            {
                Debug.LogError($"Cannot damage {networkObject.name}, it has no NetworkHealthComponent.");
                return false;
            }

            healthComponent.DamageServer(damage);
            return true;
        }
    }


}