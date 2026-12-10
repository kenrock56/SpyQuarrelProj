using System;
using Unity.Netcode;

namespace SpyQuarrelRuntime
{
    public interface IDamageable
    {
        float CurrentHealth { get; }
        float MaxHealth { get; }
		void Damage(float amount);
        
        ulong DamageObjectId { get; }
        NetworkObject DamageObject { get; }
        
    }
}
