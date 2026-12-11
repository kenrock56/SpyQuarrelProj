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

        public Action<int, int> OnAmmoUpdated;
        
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
            base.OnNetworkSpawn();
            if (IsServer)
            {
                SniperAmmo = 3;
            }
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
                
                if (CastRay(startPos, endPos, out var hit))
                {
                    if (hit.collider.gameObject != null)
                    {
                        Debug.Log($"Sniper Hit: {hit.collider.gameObject.name}");
                    }
                }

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
                _sniperAmmo.OnValueChanged += OnSniperAmmoUpdate;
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
            Debug.Log("Sniper: Casting ray");
            var ray = new Ray(startPos, endPos - startPos);
            
            if (Physics.Raycast(ray, out hit, Mathf.Infinity, _allowedLayers, QueryTriggerInteraction.Collide))
            {
                Debug.Log("Sniper: Ray Hit");
                return true;
            }
            Debug.Log("Sniper: No Ray Hit");
            return false;
        }

        public void UseAmmo()
        {
            UseAmmoRpc();
        }

        [Rpc(SendTo.Server)]
        private void UseAmmoRpc(RpcParams rpcParams = default)
        {
            if(!IsServer)return;

            SniperAmmo = Mathf.Clamp(SniperAmmo - 1, 0, 3);
        }
        
        private bool FindDamageable(GameObject go, out IDamageable damageable)
        {
            Debug.Log("Sniper: Looking for damageable");
            
            damageable = null;
            var component = go.transform.root.GetComponentsInChildren<IDamageable>().First();
            if (component == null)
            {
                Debug.Log("Sniper: No IDamageable Found");
                return false;
            }
            
            Debug.Log("Sniper: IDamageable Found");
            damageable = component;
            
            return true;
        }

        public void Shoot()
        {
            Debug.Log("Sniper: Shoot Triggered");
            
            RaycastHit hit;

            if (!CastRay(_startPos, _endPos, out hit))
            {
                Debug.Log("Sniper: No Succesfful Cast");
                return;
            }

            if (!FindDamageable(hit.collider.gameObject, out IDamageable damageable))
            {
                Debug.Log("Sniper: No Succesfful Damagable found");
                return;
            }
            
            
            Debug.Log("Sniper:  Succesfful Damage");
            Debug.Log("Sniper:  Calling Damage");

            if(!GameNetworkManager.HasInstance)return;
            
            var netRef = new NetworkObjectReference(damageable.DamageObject);
            
            
            Debug.Log("Sniper Requesting Server for Damage");
            GameNetworkManager.Instance.RequestDamageRpc(netRef, 10);
            UseAmmo();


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
