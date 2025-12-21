using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using static DescriptionCreator;

public abstract class AbstractResourceSpecial : AbstractSpecial
{
    [Header("Resource")]
    [SerializeField] private int ResourceRegen = 0;
    [SerializeField] private TextUIBar resourceBar;
    private NetworkVariable<int> resource = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    [DescriptionVariable("white")]
    public int MaxResource
    {
        get => characterStats.stats.resource.Value;
    }

    public int Resource
    {
        get => Mathf.Clamp(resource.Value, 0, characterStats.stats.resource.Value); set
        {
            resource.Value = Mathf.Clamp(value, 0, characterStats.stats.resource.Value);
        }
    }

    public override bool canUse()
    {
        return base.canUse() && HasResource();
    }

    protected virtual bool HasResource() { return true; }
    protected virtual void RemoveResource() { }

    protected void UpdateResourceBar()
    {
        if (characterStats.stats.resource.Value != 0)
            resourceBar.UpdateBar(Resource / (float)characterStats.stats.resource.Value);
        if (resource.Value == 0 && characterStats.stats.resource.Value == 0) return;
        resourceBar.Text = Resource + "/" + characterStats.stats.resource.Value;
    }

    protected override void _Start()
    {
        base._Start();
        if (IsLocalPlayer)
        {
            resource.Value = characterStats.stats.resource.Value;
            UpdateResourceBar();
        }
    }

    protected override void _OnSpecialPress(PlayerController controller)
    {
        RemoveResource();
    }

    private float resourceRegenTimer = 0f;

    protected override void _Update()
    {
        base._Update(); 
        if (IsLocalPlayer)
        {
            if (ResourceRegen > 0)
            {
                if (resourceRegenTimer <= 0f)
                {
                    if (Resource < characterStats.stats.resource.Value)
                    {
                        Resource += ResourceRegen;
                    }
                    resourceRegenTimer = 1f;
                }
                else
                    resourceRegenTimer -= Time.deltaTime;
            }
        }
        UpdateResourceBar();
    }
}
