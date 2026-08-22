using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;

public class PlayerMeeleAttack : PlayerAttack
{
    public static float PLAYER_HEAVY_TIME = 0.5f;

    private enum PlayerAttackType
    {
        Light = 0,
        Heavy = 1,
    }
    [System.Serializable]
    private class AttackSetting
    {
        public float damageMultiplier = 1;
        public float knockBack = 4;
        public float selfKnockBack = 0;
        public float stagger = 0.1f;
    }

    [SerializeField] private AttackSetting[] attackSettings = new AttackSetting[2];
    [SerializeField] private Transform hitboxes;
    [SerializeField] private float attackComboTime = 0.2f;
    [SerializeField]
    private UIBar attackHoldBar;

    private PlayerAttackType currentAttack = 0;
    private bool currentAttackFixed = false;

    public override bool CanHoldAttack => attackSettings.Length > 1;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsLocalPlayer)
            return;
        foreach (var item in hitboxes.GetComponentsInChildren<CollisionSender>())
        {
            item.onCollisionEnter += (GameObject collider, ref bool _) =>
            {
                if (collider == gameObject)
                    return;
                var stats = collider.GetComponent<CharacterStats>();
                if (stats == null) return;
                if (controller.TeamController.HasSameTeam(stats.gameObject)) return;
                if (stats != null && !stats.IsDead)
                {
                    var damage = (int)(this.stats.stats.damage.Value * attackSettings[(int)currentAttack].damageMultiplier);
                    OnAttack?.Invoke(stats.NetworkObjectId, this.stats.NetworkObjectId, ref damage);
                    stats.TakeDamage(damage, stats.GenerateKnockBack(stats.transform, transform, attackSettings[(int)currentAttack].knockBack), this.stats, CharacterStats.DamageType.Attack, attackSettings[(int)currentAttack].stagger);
                }
            };
        }
        stats.OnClientRespawn += () =>
        {
            currentAttack = 0;
        };
    }

    public void SetCurrentAttackIndex(int index)
    {
        currentAttack = (PlayerAttackType)(index%attackSettings.Length);
        currentAttackFixed = true;
    }

    protected override void OnAttackEnd()
    {

    }

    protected override void OnAttackHeldTimerChange()
    {
        const float attackHoldTimerShow = 0.15f;
        if (!attackHoldBar.gameObject.activeSelf && attackHoldTimer > attackHoldTimerShow)
            attackHoldBar.gameObject.SetActive(true);
        attackHoldBar.UpdateBar(Mathf.Clamp01((attackHoldTimer - attackHoldTimerShow) / (PLAYER_HEAVY_TIME - attackHoldTimerShow)));
    }

    public override void OnTeamAssigned()
    {
        for (int i = 0; i < hitboxes.childCount; i++)
            hitboxes.GetChild(i).gameObject.layer = gameObject.layer;
    }

    protected override void OnSelfKnockback()
    {
        var mousePosition = Camera.main.ScreenToWorldPoint(InputManager.Instance.MousePosition);
        var direction = (mousePosition - transform.position).normalized;
        controller.Movement.AddExternalForce(-direction * 2f * attackSettings[(int)currentAttack].selfKnockBack);
    }

    protected override void OnAttackTriggered()
    {
        attackHoldBar.gameObject.SetActive(false);
        if (!currentAttackFixed)
            currentAttack = attackHoldTimer >= PLAYER_HEAVY_TIME ? PlayerAttackType.Heavy : PlayerAttackType.Light;
        animator.SetInteger("attack", (int)currentAttack);
        currentAttackFixed = false;
        attackHoldTimer = 0;
    }

    protected override void _Update()
    {

    }
}
