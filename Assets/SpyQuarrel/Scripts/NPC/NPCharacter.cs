using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace SpyQuarrelRuntime
{
    public class NPCharacter : NetworkBehaviour, IAnimatorContext, IInteractable, IDamageable
    {
        [Header("Damage Refs")]
        [SerializeField]private NetworkHealthComponent _healthComponent;
        public float CurrentHealth => _healthComponent != null ? _healthComponent.CurrentHealth : 0f;
        public float MaxHealth => _healthComponent != null ? _healthComponent.MaxHealth : 0f;
        public bool IsDead => _healthComponent != null && _healthComponent.IsDead;


        public PlayerRole RequiredRole { get; set; } = PlayerRole.None;
        [field:SerializeField]public Transform UIAnchorPoint { get; set; }
        public bool HoldInteraction { get; private set; } = true;
        public float HoldInteractionTime { get; private set; } = 1.25f;
        public string InteractName => "Jeff";

        public string InteractDescription => "press blah to blah";

        public bool IsInteractable => !IsDead;
        public bool IsWorldSpaceUI { get; set; } = true;

        [Header("Patrol Settings")]
        [SerializeField] private PatrolRoute _patrolRoute;
        [SerializeField] private bool _isUsingPatrol;
        [SerializeField] private Vector3 _agentDestination;
        [SerializeField, Min(1)] private int _randomDestinationAttempts = 5;

        private int _currentPatrolIndex;

        [Header("Route Switching")]
        //amount of loops before npc can change to a different patrol route, this value is only a minimum value not the exact
        [SerializeField] private Vector2Int _loopsBeforeRouteChange = new Vector2Int(2, 4);
        [SerializeField, Range(0f, 1f)] private float _routeChangeChance = 0.6f;

        private int _pointsReachedThisLoop;
        private int _completedLoops;
        private int _loopsUntilRouteChange;

        // Server Only variable, blocks current route from being used by other NPCs
        private PatrolRoute _occupiedRoute;

        public PatrolRoute CurrentRoute => _patrolRoute;
        public bool IsPatrolling => _isUsingPatrol && _patrolRoute != null;
        private bool _hasDestinationOverride;

        [Header("References")]
        [SerializeField] private NavMeshAgent _agent;

        public NPCIdenitityProvider IdentityProvider => _identityProvider;

        [SerializeField]
        private NPCIdenitityProvider _identityProvider;

        [Header("Movement")]
        [SerializeField] private float _stoppingDistance = 0.5f;
        [SerializeField] private float _randomRange = 24f;
        [SerializeField] private float _navMeshSampleRadius = 10f;

        [Header("Network Snapshots")]
        [SerializeField] private float _snapshotRate = 15f;

        private Vector3 _networkVelocity;
        private float _nextStateTime;

        private readonly NetworkVariable<NpcType> _networkAppearance = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        

        public Vector3 Velocity
        {
            get
            {
                if (IsServer && _agent != null && _agent.enabled)
                {
                    return _agent.velocity;
                }

                return _networkVelocity;
            }
        }

        public float Speed
        {
            get
            {
                Vector3 velocity = Velocity;

                return new Vector2(velocity.x, velocity.z).magnitude;
            }
        }

        public Vector3 ForwardDirection => transform.forward;
        private bool IsAgentReady => _agent != null && _agent.enabled && _agent.isOnNavMesh;

        private void Awake()
        {
            InitComponents();
            SetupComponents();
        }

        private void InitComponents()
        {
            if (_agent == null)
            {
                _agent = transform.root.GetComponentInChildren<NavMeshAgent>(true);
            }

            if (_identityProvider == null)
            {
                _identityProvider = transform.root.GetComponentInChildren<NPCIdenitityProvider>(true);
            }

            if (_healthComponent == null)
            {
                _healthComponent = transform.root.GetComponentInChildren<NetworkHealthComponent>(true);
            }

            if (_agent != null)
            {
                _agent.stoppingDistance = _stoppingDistance;
            }
        }

        private void SetupComponents()
        {
            if (_agent == null)
                return;

            _agent.updateRotation = false;
        }

       

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            InitComponents();

            _networkAppearance.OnValueChanged += OnNetworkAppearanceChanged;

            if (_healthComponent == null)
            {
                Debug.LogError("[NPCharacter] NetworkHealthComponent reference is missing.", this);
            }
            else
            {
                _healthComponent.OnDeath += OnDeath;
            }

            if (_agent == null)
            {
                Debug.LogError("[NPCharacter] NavMeshAgent reference is missing.", this);
                return;
            }

            _networkVelocity = Vector3.zero;

            if (IsServer)
            {
                _agent.enabled = true;

                TryPlaceAgentOnNavMesh();

                if (_identityProvider != null)
                {
                    _networkAppearance.Value = _identityProvider.NpcIdentityType;
                }

                //NPCs stand idle until GameplayManager tells them to patrol
                _isUsingPatrol = false;
                _hasDestinationOverride = false;

                SendSnapshotImmediately();
            }
            else
            {
                _agent.enabled = false;
            }

            if (_identityProvider != null)
            {
                ApplyAppearance(_networkAppearance.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            _networkAppearance.OnValueChanged -= OnNetworkAppearanceChanged;

            if (_healthComponent != null)
            {
                _healthComponent.OnDeath -= OnDeath;
            }

            if (IsServer)
            {
                SetOccupiedRoute(null);
            }

            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsSpawned || _agent == null)
                return;

            if (IsServer)
            {
                if (IsAgentReady)
                {
                    TurnAgent(_agent.desiredVelocity);
                    UpdateServerMovement();
                }
                _identityProvider?.UpdateLocal();
            }
            else
            {
                _identityProvider?.UpdateRemote();
            }
        }

        private bool TryPlaceAgentOnNavMesh()
        {
            if (_agent == null || !_agent.enabled)
                return false;

            if (_agent.isOnNavMesh)
                return true;

            if (!NavMesh.SamplePosition(
                    transform.position,
                    out NavMeshHit hit,
                    _navMeshSampleRadius,
                    NavMesh.AllAreas))
            {
                Debug.LogWarning(
                    $"[NPCharacter] No NavMesh found within {_navMeshSampleRadius} of {transform.position}.",
                    this
                );

                return false;
            }

            if (!_agent.Warp(hit.position))
            {
                Debug.LogWarning("[NPCharacter] Could not warp agent onto the NavMesh.", this);
                return false;
            }

            return true;
        }

        private void TurnAgent(Vector3 direction)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.01f)
                return;

            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized);

            var rot = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 15f);
            
            transform.rotation = rot;
        }

        public void SetRouteRpc(PatrolRouteReference routeReference)
        {
            if (!IsSpawned) return;

            if (IsServer)
            {
                ApplyRouteReference(routeReference);
            }
            else
            {
                RequestSetRouteRpc(routeReference);
            }
            
            StartPatrol();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSetRouteRpc(PatrolRouteReference routeReference)
        {
            ApplyRouteReference(routeReference);
        }

        private void ApplyRouteReference(PatrolRouteReference routeReference)
        {
            if (!IsServer) return;

            if (PatrolManager.Instance == null)
            {
                Debug.LogWarning("[NPCharacter] PatrolManager instance is missing.", this);
                return;
            }

            if (!PatrolManager.Instance.TryGetRouteFromIndex(routeReference.IndexInList, out PatrolRoute route))
            {
                Debug.LogWarning($"[NPCharacter] Could not find patrol route at index {routeReference.IndexInList}.", this);
                return;
            }

            SetRoute(route);
        }

        private void SetRoute(PatrolRoute route)
        {
            if (!IsServer)
            {
                Debug.LogWarning("[NPCharacter] Patrol routes must be assigned by the server.", this);
                return;
            }

            if(IsDead)return;

            StopPatrolServer();

            _patrolRoute = route;
            _currentPatrolIndex = 0;
            ResetLoopCounters();

            if (_patrolRoute == null || _patrolRoute.PatrolPoints == null || _patrolRoute.PatrolPoints.Length == 0)
            {
                SetOccupiedRoute(null);
                return;
            }

            SetOccupiedRoute(_patrolRoute);
            StartPatrolServer();
        }

        //Server only, joins the best nearby route and starts walking it
        public void BeginPatrol()
        {
            if (!IsServer || !IsSpawned || IsDead)
                return;

            if (!PatrolManager.HasInstance)
            {
                Debug.LogWarning("[NPCharacter] PatrolManager instance is missing.", this);
                return;
            }

            if (!PatrolManager.Instance.TryGetStartingRoute(transform.position, out PatrolRoute route))
            {
                Debug.LogWarning("[NPCharacter] No patrol route to join.", this);
                return;
            }

            SetUpdateRotation(false);
            SetRoute(route);
        }

        //Server only, stops patrolling and leaves the current route
        public void EndPatrol()
        {
            if (!IsServer || !IsSpawned)
                return;

            StopPatrolServer();
            SetOccupiedRoute(null);
        }

        //Runs on every peer when this NPC is shot
        private void OnDeath()
        {
            //Death animation goes here later

            if(!IsServer)return;

            StopAi();
        }

        //Server only, stops patrolling for good and tells clients its standing still
        private void StopAi()
        {
            StopPatrolServer();
            SetOccupiedRoute(null);

            _patrolRoute = null;
            _isUsingPatrol = false;
            _hasDestinationOverride = false;

            if (_agent != null && _agent.enabled)
            {
                _agent.enabled = false;
            }

            SendVelocityRpc(Vector3.zero);
        }

        private void SetOccupiedRoute(PatrolRoute route)
        {
            if (_occupiedRoute == route)return;

            if (PatrolManager.HasInstance)
            {
                PatrolManager.Instance.RemoveOccupant(_occupiedRoute);
                PatrolManager.Instance.AddOccupant(route);
            }

            _occupiedRoute = route;
        }

        private void ResetLoopCounters()
        {
            _pointsReachedThisLoop = 0;
            _completedLoops = 0;

            int min = Mathf.Max(1, _loopsBeforeRouteChange.x);
            int max = Mathf.Max(min, _loopsBeforeRouteChange.y);
            _loopsUntilRouteChange = Random.Range(min, max + 1);
        }

        private void OnPatrolPointReached()
        {
            int pointCount = _patrolRoute != null && _patrolRoute.PatrolPoints != null
                ? _patrolRoute.PatrolPoints.Length
                : 0;

            _pointsReachedThisLoop++;

            if (pointCount > 0 && _pointsReachedThisLoop >= pointCount)
            {
                _pointsReachedThisLoop = 0;
                _completedLoops++;

                if (TryChangeRoute())
                    return;
            }

            ChooseNewDestination();
        }

        private bool TryChangeRoute()
        {
            if (_completedLoops < _loopsUntilRouteChange)
                return false;

            //Roll again after another few loops whether or not we move
            int min = Mathf.Max(1, _loopsBeforeRouteChange.x);
            int max = Mathf.Max(min, _loopsBeforeRouteChange.y);
            _completedLoops = 0;
            _loopsUntilRouteChange = Random.Range(min, max + 1);

            if (Random.value > _routeChangeChance)
                return false;

            if (!PatrolManager.HasInstance)
                return false;

            if (!PatrolManager.Instance.TryGetNearbyRoute(_patrolRoute, transform.position, out PatrolRoute nextRoute))
                return false;

            SetRoute(nextRoute);
            return true;
        }

        public void SetAppearance(NpcType identity)
        {
            if (_identityProvider == null)
                return;

            if (!IsSpawned)
            {
                ApplyAppearance(identity);
                return;
            }

            if (IsServer)
            {
                SetAppearanceServer(identity);
            }
            else
            {
                RequestSetAppearanceRpc(identity);
            }
        }

        private void SetAppearanceServer(NpcType identity)
        {
            if (!IsServer)
                return;

            bool valueChanged = !_networkAppearance.Value.Equals(identity);

            _networkAppearance.Value =
                identity;

            if (valueChanged)
                return;

            ApplyAppearance(identity);
            RebuildAppearanceRpc(identity);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSetAppearanceRpc(NpcType identity)
        {
            SetAppearanceServer(identity);
        }

        [Rpc(SendTo.NotServer)]
        private void RebuildAppearanceRpc(NpcType identity)
        {
            ApplyAppearance(identity);
        }

        private void OnNetworkAppearanceChanged(NpcType previousIdentity, NpcType newIdentity)
        {
            ApplyAppearance(newIdentity);
        }

        private void ApplyAppearance(NpcType identity)
        {
            if (_identityProvider == null)
                return;

            _identityProvider.SetAppearance(identity);
        }

        private void UpdateServerMovement()
        {
            bool reachedDestination =
                !_agent.pathPending &&
                _agent.hasPath &&
                _agent.remainingDistance <=
                _agent.stoppingDistance;

            bool hasNoPath =
                !_agent.pathPending &&
                !_agent.hasPath;

            if (_hasDestinationOverride)
            {
                if (reachedDestination || hasNoPath)
                {
                    _hasDestinationOverride = false;
                    _agent.ResetPath();
                }
            }
            else if (_isUsingPatrol &&
                     (reachedDestination || hasNoPath))
            {
                OnPatrolPointReached();
            }

            if (Time.time < _nextStateTime)
                return;

            float timeDelta =
                1f / Mathf.Max(1f, _snapshotRate);

            _nextStateTime =
                Time.time + timeDelta;

            SendVelocityRpc(_agent.velocity);
        }

        public void StartPatrol()
        {
            if (!IsSpawned)
                return;

            SetUpdateRotation(false);

            if (IsServer)
            {
                StartPatrolServer();
            }
            else
            {
                StartPatrolRpc();
            }
        }

        public void StopPatrol()
        {
            if (!IsSpawned)
                return;

            SetUpdateRotation(true);

            if (IsServer)
            {
                StopPatrolServer();
            }
            else
            {
                StopPatrolRpc();
            }
        }

        private void SetUpdateRotation(bool shouldUpdate)
        {
            if (_agent != null)
            {
                _agent.updateRotation = shouldUpdate;
            }
        }

        public void RequestDestination(Vector3 destination)
        {
            if (!IsSpawned)
                return;

            if (IsServer)
            {
                SetDestinationOverride(destination);
            }
            else
            {
                RequestDestinationRpc(destination);
            }
        }

        public void RequestRandomDestination()
        {
            if (!IsSpawned)
                return;

            if (IsServer)
            {
                SetRandomDestinationOverride();
            }
            else
            {
                RequestRandomDestinationRpc();
            }
        }


        public void OnInteractEnter(Interactor interactor)
        {
            
        }

        public void OnInteractHover(Interactor interactor)
        {
            
        }

        public void OnInteractExit(Interactor interactor)
        {
            Debug.Log("OnInteractExit");
        }

        public void Damage(float amount)
        {
            if(_healthComponent == null)return;

            _healthComponent.Damage(amount);
        }

        public ulong DamageObjectId => _healthComponent != null ? _healthComponent.DamageObjectId : 0;
        public NetworkObject DamageObject => _healthComponent != null ? _healthComponent.DamageObject : null;

        public void Interact(Interactor interactor)
        {
            if (interactor == null)
                return;

            if (interactor.transform.root.TryGetComponent(out SpyCharacter spyCharacter))
            {
                spyCharacter.SetAppearance(_identityProvider.NpcIdentityType);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StartPatrolRpc()
        {
            StartPatrolServer();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StopPatrolRpc()
        {
            StopPatrolServer();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestDestinationRpc(Vector3 destination)
        {
            SetDestinationOverride(destination);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestRandomDestinationRpc()
        {
            SetRandomDestinationOverride();
        }

        private void StartPatrolServer()
        {
            if (!IsServer ||
                !IsAgentReady)
            {
                return;
            }

            PatrolPoint[] patrolPoints =
                _patrolRoute != null
                    ? _patrolRoute.PatrolPoints
                    : null;

            if (patrolPoints == null ||
                patrolPoints.Length == 0)
            {
                Debug.LogWarning(
                    "[NPCharacter] Cannot start patrol because no patrol route or patrol points are assigned.",
                    this
                );

                return;
            }

            _agent.ResetPath();

            _hasDestinationOverride = false;
            _isUsingPatrol = true;

            SetInitialPatrolIndex();
            ChooseNewDestination();
        }

        private void StopPatrolServer()
        {
            if (!IsServer ||
                !IsAgentReady)
            {
                return;
            }

            _isUsingPatrol = false;
            _hasDestinationOverride = false;

            _agent.ResetPath();
        }

        private void SetDestinationOverride(
            Vector3 destination)
        {
            if (!IsServer ||
                !IsAgentReady)
            {
                return;
            }

            StopPatrolServer();

            if (TrySetDestination(destination))
            {
                _hasDestinationOverride = true;
            }
        }

        private void SetRandomDestinationOverride()
        {
            if (!IsServer ||
                !IsAgentReady)
            {
                return;
            }

            StopPatrolServer();

            if (TrySetRandomDestination())
            {
                _hasDestinationOverride = true;
            }
        }

        private void ChooseNewDestination()
        {
            if (!IsServer ||
                !_isUsingPatrol ||
                !IsAgentReady)
            {
                return;
            }

            if (TrySetNextPatrolDestination())
                return;

            StopPatrolServer();

            Debug.LogWarning(
                "[NPCharacter] Patrol stopped because no valid patrol destination could be found.",
                this
            );
        }

        private bool TrySetNextPatrolDestination()
        {
            PatrolPoint[] patrolPoints =
                _patrolRoute != null
                    ? _patrolRoute.PatrolPoints
                    : null;

            if (patrolPoints == null ||
                patrolPoints.Length == 0)
            {
                return false;
            }

            _currentPatrolIndex =
                Mathf.Abs(_currentPatrolIndex) %
                patrolPoints.Length;

            for (int i = 0;
                 i < patrolPoints.Length;
                 i++)
            {
                int pointIndex =
                    (_currentPatrolIndex + i) %
                    patrolPoints.Length;

                PatrolPoint patrolPoint =
                    patrolPoints[pointIndex];

                if (patrolPoint == null)
                    continue;

                if (!TrySetDestination(
                        patrolPoint.transform.position))
                {
                    continue;
                }

                _currentPatrolIndex =
                    (pointIndex + 1) %
                    patrolPoints.Length;

                return true;
            }

            return false;
        }

        private bool TrySetRandomDestination()
        {
            if (!IsServer ||
                !IsAgentReady)
            {
                return false;
            }

            int attempts = Mathf.Max(
                1,
                _randomDestinationAttempts
            );

            for (int i = 0; i < attempts; i++)
            {
                Vector3 randomOffset = new Vector3(
                    Random.Range(
                        -_randomRange,
                        _randomRange
                    ),
                    0f,
                    Random.Range(
                        -_randomRange,
                        _randomRange
                    )
                );

                Vector3 randomPosition =
                    transform.position + randomOffset;

                if (TrySetDestination(randomPosition))
                {
                    return true;
                }
            }

            Debug.LogWarning(
                $"[NPCharacter] Could not find a valid random destination after {attempts} attempts.",
                this
            );

            return false;
        }

        private bool TrySetDestination(
            Vector3 requestedPosition)
        {
            if (!IsServer ||
                !IsAgentReady)
            {
                return false;
            }

            if (!NavMesh.SamplePosition(
                    requestedPosition,
                    out NavMeshHit hit,
                    _navMeshSampleRadius,
                    NavMesh.AllAreas))
            {
                return false;
            }

            NavMeshPath path =
                new NavMeshPath();

            if (!_agent.CalculatePath(
                    hit.position,
                    path))
            {
                return false;
            }

            if (path.status !=
                NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            if (!_agent.SetPath(path))
            {
                return false;
            }

            _agentDestination =
                hit.position;

            return true;
        }

        public void SetAnimation(
            NpcAnimState animState)
        {
            IdentityProvider.SetAnimation(animState);
        }

        private void SetInitialPatrolIndex()
        {
            _currentPatrolIndex = 0;

            if (_patrolRoute == null)
                return;

            PatrolPoint[] patrolPoints =
                _patrolRoute.PatrolPoints;

            if (patrolPoints == null ||
                patrolPoints.Length == 0)
            {
                return;
            }

            float closestDistance =
                float.PositiveInfinity;

            for (int i = 0;
                 i < patrolPoints.Length;
                 i++)
            {
                PatrolPoint patrolPoint =
                    patrolPoints[i];

                if (patrolPoint == null)
                    continue;

                float distance = (
                    patrolPoint.transform.position -
                    transform.position
                ).sqrMagnitude;

                if (distance >= closestDistance)
                    continue;

                closestDistance = distance;
                _currentPatrolIndex = i;
            }
        }

        private void SendSnapshotImmediately()
        {
            if (!IsServer)
                return;

            Vector3 velocity =
                _agent != null &&
                _agent.enabled
                    ? _agent.velocity
                    : Vector3.zero;

            SendVelocityRpc(velocity);
        }

        private void OnCollisionEnter(
            Collision other)
        {
            if (other.collider.transform.root.gameObject
                    .TryGetComponent(out Player player) ||
                other.collider.TryGetComponent(
                    out PlayerCharacter playerCharacter))
            {
                SetAnimation(NpcAnimState.Move);
            }
        }

        [Rpc(SendTo.NotServer)]
        private void SendVelocityRpc(Vector3 velocity)
        {
            _networkVelocity = velocity;
        }

        
        #if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!_patrolRoute) return;
            _patrolRoute.DrawPatrolPoints(Color.yellow);
        }
#endif
    }
}