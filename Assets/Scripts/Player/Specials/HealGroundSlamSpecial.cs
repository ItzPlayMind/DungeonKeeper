using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Networking;

public class HealGroundSlamSpecial : KnockBackSpecial
{
    [DescriptionCreator.DescriptionVariable("white")]
    [SerializeField] private int stunDuration = 2;
    [DescriptionCreator.DescriptionVariable("white")]
    [SerializeField] private int newKneelAmount = 20;
    [DescriptionCreator.DescriptionVariable("white")]
    [SerializeField] private int hitCount = 5;
    [DescriptionCreator.DescriptionVariable("white")]
    [SerializeField] private int hitKneelDuration = 5;

    [DescriptionCreator.DescriptionVariable("white")]
    public int KneelAmount { get => HasUpgradeUnlocked(0) ? newKneelAmount : amount; }


    protected override void RemoveResource()
    {
        Resource -= 50;
    }

    protected override bool HasResource()
    {
        return Resource >= 50;
    }

    private int currentHitCount = 0;

    protected override void OnSpecialHit(CharacterStats enemyStats)
    {
        base.OnSpecialHit(enemyStats);
        if (!HasUpgradeUnlocked(1)) return;
        var effectManager = enemyStats.GetComponent<EffectManager>();
        if (effectManager != null)
            effectManager.AddEffect("stunned", stunDuration, 1, characterStats);
    }

    protected override void _Start()
    {
        base._Start();
        if (!IsLocalPlayer) return;
        var playerAttack = GetComponent<PlayerAttack>();
        playerAttack.OnAttack += (ulong target, ulong user, ref int amount) =>
        {
            if (HasUpgradeUnlocked(2))
            {
                currentHitCount++;
                if (currentHitCount >= hitCount)
                {
                    var targetObj = NetworkManager.SpawnManager.SpawnedObjects[target];
                    if (targetObj != null)
                    {
                        var effectManager = targetObj.GetComponent<EffectManager>();
                        if (effectManager != null)
                        {
                            effectManager.AddEffect("kneel", hitKneelDuration, KneelAmount, characterStats);
                            currentHitCount = 0;
                        }
                    }
                }
            }
        };
    }
}
