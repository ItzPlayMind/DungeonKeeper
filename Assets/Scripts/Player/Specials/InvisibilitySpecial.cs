using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class InvisibilitySpecial : AbstractSpecial
{
    [SerializeField]
    [DescriptionCreator.DescriptionVariable("white")] private int speedIncrease = 20;
    [SerializeField]
    [DescriptionCreator.DescriptionVariable("white")] private int cripple = 80;
    [SerializeField]
    [DescriptionCreator.DescriptionVariable("white")] private int crippleTime = 1;
    public override bool CanMoveWhileUsing() => true;

    private PlayerMeeleAttack attack;
    private PlayerController playerController;
    private EffectManager effectManager;
    protected override void _Start()
    {
        effectManager = GetComponent<EffectManager>();
        attack = controller.Attack as PlayerMeeleAttack;
        if (!IsLocalPlayer) return;
        playerController = GetComponent<PlayerController>();
        playerController.OnKill += () =>
        {
            if (HasUpgradeUnlocked(2))
                SetCooldown(0);
        };
        characterStats.stats.speed.ChangeValueAdd += InvisSpeed;
        effectManager.OnEffectApplied += (Effect effect) =>
        {
            if(effect.ID == "invisible")
            {
                this.attack.SetCurrentAttackIndex(1);
                if (HasUpgradeUnlocked(1))
                    this.attack.OnAttack += CrippleTarget;
            }
        };
    }

    protected override void _OnSpecialFinish(PlayerController controller)
    {
        effectManager.AddEffect("invisible", 10, 1, characterStats);
        StartCooldown();
    }

    private void CrippleTarget(ulong target, ulong damager, ref int amount)
    {
        var manager = NetworkManager.Singleton.SpawnManager.SpawnedObjects[target]?.GetComponent<EffectManager>();
        if (manager != null)
            manager.AddEffect("slow", crippleTime, cripple, characterStats);
        this.attack.OnAttack -= CrippleTarget;
    }

    private void InvisSpeed(ref int speed, int oldSpeed)
    {
        if (effectManager.HasEffect("invisibile") && HasUpgradeUnlocked(0))
        {
            speed += speedIncrease;
        }
    }

    protected override void _OnSpecialPress(PlayerController controller)
    {
        Use();
    }
}
