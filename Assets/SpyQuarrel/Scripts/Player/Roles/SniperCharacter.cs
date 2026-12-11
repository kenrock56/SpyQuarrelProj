using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    public class SniperCharacter : Player
    {
        [SerializeField] private LineRenderer _laserRenderer;

        private Interactor _interactor;
        
        [SerializeField]private SniperHUD _sniperHUD;
        
        private Vector3 _startPos;
        private Vector3 _endPos;

        public int SniperAmmo
        {
            get => _sniperAmmo.Value;
            private set => _sniperAmmo.Value = value;
        }

        public int MaxAmmo => _maxAmmo;

        public Action<int, int> OnAmmoUpdated;

        [Header("Shot Settings")]
        [SerializeField] private int _maxAmmo = 3;
        [SerializeField] private float _shotDamage = 100f;

        private readonly NetworkVariable<int> _sniperAmmo = new NetworkVariable<int>(writePerm:NetworkVariableWritePermission.Server, readPerm:NetworkVariableReadPermission.Everyone);
        public readonly NetworkVariable<SniperLaserData> LaserData = new NetworkVariable<SniperLaserData>(writePerm: NetworkVariableWritePermission.Owner, readPerm:  NetworkVariableReadPermission.Everyone);
        [SerializeField]private LayerMask _allowedLayers;

        protected override void Awake()
        {
            base.Awake();
            
            _interactor = GetComponent<Interactor>();
            if (_interactor == null)
            {
                _interactor = GetComponentInChildren<Interactor>();
            }

            if(_laserRenderer != null)
            {
                _laserRenderer.positionCount = 2;
            }
            Debug.Log(_interactor ? "Interactor found"  : "Interactor not found");
        }
        
        public override void OnNetworkSpawn()
        {
            // Subscribe before base so the HUD hears the first ammo value on the host
            _sniperAmmo.OnValueChanged += OnSniperAmmoUpdate;

            base.OnNetworkSpawn();
            if (IsServer)
            {
                SniperAmmo = _maxAmmo;
            }
        }

        public override void OnNetworkDespawn()
        {
            _sniperAmmo.OnValueChanged -= OnSniperAmmoUpdate;

            base.OnNetworkDespawn();
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();

            if (IsOwner)
            {
                if(_interactor == null)return;
                var startPos = _interactor.InteractStartPos;
                var endPos = _interactor.InteractEndPos;
                SetStartPos(startPos);
                SetEndPos(endPos);

                Debug.DrawLine(startPos, endPos, Color.blue);

                var dataStart = startPos.y;
                
                var data = new SniperLaserData(endPos, dataStart);
                
                LaserData.Value = data;
            }
            else
            {
                var startPos = Character.transform.position;
                startPos.y = LaserData.Value.StartYPos;

                var endPos = LaserData.Value.EndPos;
                
                SetStartPos(startPos);
                SetEndPos(endPos);
            }
        }

        protected override void EnableLocalItems()
        {
            base.EnableLocalItems();
            if (_sniperHUD != null)
            {
                _sniperHUD.EnableHUD();
            }

        }

        private void OnSniperAmmoUpdate(int previousValue, int newValue)
        {
            OnAmmoUpdated?.Invoke(previousValue, newValue);
        }

        protected override void DisableLocalItems()
        {
            base.DisableLocalItems();
            if (_sniperHUD != null)
            {
                _sniperHUD.DisableHUD();
            }
        }

        private bool CastRay(Vector3 startPos, Vector3 endPos, out RaycastHit hit)
        {
            var ray = new Ray(startPos, endPos - startPos);

            if (Physics.Raycast(ray, out hit, Mathf.Infinity, _allowedLayers, QueryTriggerInteraction.Collide))
            {
                Debug.Log($"Sniper: Ray Hit {hit.collider.gameObject.name}");
                return true;
            }
            Debug.Log("Sniper: No Ray Hit");
            return false;
        }

        // Only the Spy and NPCs can be shot, anything else (walls, props, other players) is not a target
        private bool FindValidTarget(GameObject go, out IDamageable damageable)
        {
            damageable = null;

            if(go == null)return false;

            var root = go.transform.root;

            if (root.GetComponentInChildren<SpyCharacter>() is SpyCharacter spy)
            {
                damageable = spy;
            }
            else if (root.GetComponentInChildren<NPCharacter>() is NPCharacter npc)
            {
                damageable = npc;
            }

            if (damageable == null || damageable.DamageObject == null)
            {
                Debug.Log($"Sniper: {go.name} is not a valid target");
                damageable = null;
                return false;
            }

            Debug.Log($"Sniper: Valid target {root.name}");
            return true;
        }

        public void Shoot()
        {
            Debug.Log("Sniper: Shoot Triggered");

            if(!IsOwner)return;

            if (SniperAmmo <= 0)
            {
                Debug.Log("Sniper: Out of ammo");
                return;
            }

            // No valid target under the crosshair, don't fire or spend ammo
            if (!CastRay(_startPos, _endPos, out RaycastHit hit))return;
            if (!FindValidTarget(hit.collider.gameObject, out IDamageable damageable))return;

            Debug.Log("Sniper: Requesting server for hit");
            ShootRpc(new NetworkObjectReference(damageable.DamageObject));
        }

        // Server owns the ammo, so every shot goes through here and is checked again
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ShootRpc(NetworkObjectReference targetRef, RpcParams rpcParams = default)
        {
            if(!IsServer)return;

            if (SniperAmmo <= 0)
            {
                Debug.Log("Sniper: Server rejected shot, out of ammo");
                return;
            }

            if (!targetRef.TryGet(out NetworkObject targetObject) || !FindValidTarget(targetObject.gameObject, out _))
            {
                Debug.Log("Sniper: Server rejected shot, no valid target");
                return;
            }

            SniperAmmo = Mathf.Clamp(SniperAmmo - 1, 0, _maxAmmo);

            if(!GameNetworkManager.HasInstance)return;

            GameNetworkManager.Instance.RequestDamageRpc(targetRef, _shotDamage);
        }
        
        private void SetStartPos(Vector3 pos)
        {
            _startPos = pos;
            SetPos(0, pos);
        }
        private void SetEndPos(Vector3 pos)
        {
            _endPos = pos;
            SetPos(1, pos);
        }

        private void SetPos(int index, Vector3 pos)
        {
            if(_laserRenderer == null)return;
            _laserRenderer.SetPosition(index, pos);
        }

        private void OnDrawGizmos()
        {
            // if (Application.isPlaying)
            // {
            //     var ray = new Ray(transform.position, transform.forward);
            //     Gizmos.DrawRay(ray);
            // }
            
        }
    }
    
    
}
