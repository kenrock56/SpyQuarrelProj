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
        [Tooltip("Every hit kills, whatever the target's health")]
        [SerializeField] private bool _oneShotKill = true;

        //Only once the hiding phase is over
        private static bool CanShoot => GameNetworkManager.HasInstance && GameNetworkManager.Instance.IsMatchLive;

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
            //Subscribe before base so the HUD hears the first ammo value on the host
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
            return CastRay(new Ray(startPos, endPos - startPos), out hit);
        }

        private readonly RaycastHit[] _rayHits = new RaycastHit[16];

        //Closest hit that isnt the sniper.player itself
        private bool CastRay(Ray ray, out RaycastHit hit)
        {
            hit = default;

            int count = Physics.RaycastNonAlloc(ray, _rayHits, Mathf.Infinity, _allowedLayers, QueryTriggerInteraction.Collide);
            float closest = Mathf.Infinity;
            var ownRoot = transform.root;

            for (int i = 0; i < count; i++)
            {
                if(_rayHits[i].collider.transform.root == ownRoot)continue;
                if(_rayHits[i].distance >= closest)continue;

                closest = _rayHits[i].distance;
                hit = _rayHits[i];
            }

            if (hit.collider != null)
            {
                Debug.Log($"Sniper: Ray Hit {hit.collider.gameObject.name}");
                return true;
            }

            Debug.Log("Sniper: No Ray Hit");
            return false;
        }

        //Only the spy and NPCs can be shot, anything else is not a target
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

            //Already dead, dont waste a bullet
            if (damageable.CurrentHealth <= 0f)
            {
                Debug.Log($"Sniper: {root.name} is already dead");
                damageable = null;
                return false;
            }

            Debug.Log($"Sniper: Valid target {root.name}");
            return true;
        }

        //Aim from the camera the player sees through, the head can be offset by Cinemachine
        private Ray GetAimRay()
        {
            var viewCamera = Camera.main;

            if (viewCamera == null)
                return new Ray(_startPos, _endPos - _startPos);

            return new Ray(viewCamera.transform.position, viewCamera.transform.forward);
        }

        public void Shoot()
        {
            Debug.Log("Sniper: Shoot Triggered");

            if(!IsOwner)return;

            if (!CanShoot || !IsInputEnabled)
            {
                Debug.Log("Sniper: Can't shoot yet");
                return;
            }

            if (SniperAmmo <= 0)
            {
                Debug.Log("Sniper: Out of ammo");
                return;
            }

            //No valid target under the crosshair, dont fire or spend ammo
            if (!CastRay(GetAimRay(), out RaycastHit hit))return;
            if (!FindValidTarget(hit.collider.gameObject, out IDamageable damageable))return;

            Debug.Log("Sniper: Requesting server for hit");
            ShootRpc(new NetworkObjectReference(damageable.DamageObject));
        }

        //Ammo is server owned, so every shot is checked again here to stay accurate
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ShootRpc(NetworkObjectReference targetRef, RpcParams rpcParams = default)
        {
            if(!IsServer)return;

            if (!CanShoot)
            {
                Debug.Log("Sniper: Server rejected shot, match isn't live");
                return;
            }

            if (SniperAmmo <= 0)
            {
                Debug.Log("Sniper: Server rejected shot, out of ammo");
                return;
            }

            if (!targetRef.TryGet(out NetworkObject targetObject) || !FindValidTarget(targetObject.gameObject, out IDamageable damageable))
            {
                Debug.Log("Sniper: Server rejected shot, no valid target");
                return;
            }

            SniperAmmo = Mathf.Clamp(SniperAmmo - 1, 0, _maxAmmo);

            float damage = _oneShotKill ? Mathf.Max(_shotDamage, damageable.MaxHealth) : _shotDamage;

            //executed on the server instantly, a spy kill ends the match before checking for ammo
            GameNetworkManager.Instance.DamageTargetServer(targetRef, damage);

            if (SniperAmmo <= 0)
            {
                GameNetworkManager.Instance.OnSniperOutOfAmmo();
            }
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
