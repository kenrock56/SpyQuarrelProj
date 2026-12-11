using System;
using Unity.Netcode;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    public class NetworkHealthComponent : NetworkBehaviour, IDamageable
    {
        public ulong DamageObjectId => NetworkObject.NetworkObjectId;
        public NetworkObject DamageObject => NetworkObject;

        [SerializeField]private float _currentHealth;
        [SerializeField]private float _maxHealth;
        
        public event Action OnDamage;
        public event Action OnHeal;
        //Fires once on every peer when health hits zero
        public event Action OnDeath;
        
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => _maxHealth;
        public bool IsDead => _currentHealth <= 0f;

        void Awake()
        {
            _maxHealth = 100;
            _currentHealth = _maxHealth;
        }

        public override void OnNetworkSpawn()
        {
            Debug.Log($"Current Health: {_currentHealth}");
            Debug.Log($"Max Health: {_maxHealth}");
        }

        public void Damage(float amount)
        {
            if(IsDead)return;

            _currentHealth =  Mathf.Clamp(_currentHealth - amount, 0f, _maxHealth);
            
            OnDamage?.Invoke();

            if (IsDead)
            {
                OnDeath?.Invoke();
            }
        }

        //Server only, damages here first so death is known straight away, then on the clients
        public void DamageServer(float amount)
        {
            if(!IsServer)return;

            Damage(amount);
            BroadcastDamageToClientsRpc(amount);
        }

        public void Heal(float amount)
        {
            if(Mathf.Approximately(_currentHealth, _maxHealth))return;
            
            _currentHealth = Mathf.Clamp(_currentHealth + amount, 0f, _maxHealth);
            OnHeal?.Invoke();
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void BroadcastDamageRpc(float amount)
        {
            Damage(amount);
        }

        [Rpc(SendTo.NotServer)]
        private void BroadcastDamageToClientsRpc(float amount)
        {
            Damage(amount);
        }
        
    }
}
