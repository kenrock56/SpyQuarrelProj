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
        
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => _maxHealth;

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
            _currentHealth =  Mathf.Clamp(_currentHealth - amount, 0f, _maxHealth);
            
            OnDamage?.Invoke();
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
        
    }
}
