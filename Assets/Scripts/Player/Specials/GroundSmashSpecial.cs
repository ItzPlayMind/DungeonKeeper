using System.Collections;
using System.Collections.Generic;
using System.Data;
using Unity.VisualScripting.Antlr3.Runtime.Misc;
using UnityEngine;
using UnityEngine.Rendering;

public class GroundSmashSpecial : KnockBackSpecial
{
    [SerializeField]
    [DescriptionCreator.DescriptionVariable("white")] private int valueIncrease = 20;
    [SerializeField]
    [DescriptionCreator.DescriptionVariable("white")] private int rageGainIncrease = 100;

    private Vector3 originalSize;
    private List<CharacterStats> hits = new List<CharacterStats>();

    protected override void _Start()
    {
        base._Start();
        originalSize = transform.localScale;
        if (!IsLocalPlayer) return;
        characterStats.stats.attackSpeed.ChangeValueAdd += (ref int value, int old) =>
        {
            if (HasUpgradeUnlocked(2) && Resource >= characterStats.stats.resource.Value)
                value += valueIncrease;
        };
        characterStats.stats.damageReduction.ChangeValueAdd += (ref int value, int old) =>
        {
            if (HasUpgradeUnlocked(2) && Resource >= characterStats.stats.resource.Value)
                value += valueIncrease;
        };
        characterStats.OnClientTakeDamage += (ulong damager, int damage, CharacterStats.DamageType type) =>
        {
            if (HasUpgradeUnlocked(0)) {
                float increase = (damage / (float)characterStats.stats.health.Value) * 100 * 2;
                if (HasUpgradeUnlocked(1))
                    increase *= 1 + (rageGainIncrease / 100f);
                Resource += (int)(increase);
            }
        };
    }

    protected override void _Update()
    {
        base._Update();
        if (!IsLocalPlayer) return;
        if (HasUpgradeUnlocked(2))
        {
            if (Resource >= characterStats.stats.resource.Value)
                transform.localScale = originalSize * (1+valueIncrease/100f);
            else
                transform.localScale = originalSize;
        }
    }

    protected override void OnActiveOver()
    {
        StartCooldown();
    }

    protected override void OnSpecialHit(CharacterStats enemyStats)
    {
        base.OnSpecialHit(enemyStats);
        hits.Add(enemyStats);
    }

    protected override void _OnSpecialPress(PlayerController controller)
    {
        base._OnSpecialPress(controller);
        if(IsActive && HasUpgradeUnlocked(0))
        {
            foreach (var hit in hits)
            {
                hit.TakeDamage(0, hit.GenerateKnockBack(transform, hit.transform, Vector2.Distance(transform.position, hit.transform.position)*knockBackForce), characterStats);
            }
        }
    }

    protected override void _OnSpecialFinish(PlayerController controller)
    {
        Finish();
        if (HasUpgradeUnlocked(0) && !IsActive)
            StartActive();
        else
        {
            base._OnSpecialFinish(controller);
            hits.Clear();
        }
        characterStats.Heal((int)((Resource / 100f) * characterStats.stats.health.Value), characterStats);
        Resource = 0;
    }
}
