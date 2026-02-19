using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;
using static NetworkStatBlock;

[System.Serializable]
public class NetworkStatBlock : StatBlock
{
    [System.Serializable]
    public class NetworkStat<T> : Stat<T>
    {
        [SerializeField] private NetworkVariable<T> value;
        NetworkStatContainer container;
        public NetworkStat(T baseValue) : base(baseValue)
        {
        }

        public override T Value
        {
            get
            {
                if (!container.IsOwner) return value.Value ?? default;
                var baseValue = base.Value;
                return baseValue;
            }
            set => base.Value = value;
        }

        public void Recalculate()
        {
            if (container.IsOwner)
                value.Value = Value;
        }

        public void Setup(NetworkVariable<T> variable, NetworkStatContainer container)
        {
            value = variable;
            this.container = container;
            value.OnValueChanged += (_, _) => base.OnChangeValue?.Invoke();
            if (container.IsOwner)
                this.value.Value = BaseValue;
        }
    }

    public NetworkStatBlock(int damage, int specialDamage, int attackSpeed, int speed, int health, int damageReduction, int resource = 0) : base(damage, specialDamage, attackSpeed, speed, health, damageReduction, resource)
    { }

    public void Recalculate()
    {
        (damage as NetworkStat<int>).Recalculate();
        (specialDamage as NetworkStat<int>).Recalculate();
        (attackSpeed as NetworkStat<int>).Recalculate();
        (speed as NetworkStat<int>).Recalculate();
        (damageReduction as NetworkStat<int>).Recalculate();
        (resource as NetworkStat<int>).Recalculate();
        (health as NetworkStat<int>).Recalculate();
    }

    public void Setup(NetworkStatContainer container)
    {
        damage = new NetworkStat<int>(damage.BaseValue);
        specialDamage = new NetworkStat<int>(specialDamage.BaseValue);
        attackSpeed = new NetworkStat<int>(attackSpeed.BaseValue);
        speed = new NetworkStat<int>(speed.BaseValue);
        health = new NetworkStat<int>(health.BaseValue);
        damageReduction = new NetworkStat<int>(damageReduction.BaseValue);
        resource = new NetworkStat<int>(resource.BaseValue);
        (damage as NetworkStat<int>).Setup(container.damage, container);
        (specialDamage as NetworkStat<int>).Setup(container.specialDamage, container);
        (attackSpeed as NetworkStat<int>).Setup(container.attackSpeed, container);
        (speed as NetworkStat<int>).Setup(container.speed, container);
        (damageReduction as NetworkStat<int>).Setup(container.damageReduction, container);
        (resource as NetworkStat<int>).Setup(container.resource, container);
        (health as NetworkStat<int>).Setup(container.health, container);
    }
}
