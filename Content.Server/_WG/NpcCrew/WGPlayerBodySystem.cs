using Content.Shared.Mobs.Components;
using Robust.Shared.Player;

namespace Content.Server._WG.NpcCrew;

/// <summary>Marks every mob a player is put into with <see cref="WGPlayerBodyComponent"/>.</summary>
public sealed class WGPlayerBodySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
    }

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        if (HasComp<MobStateComponent>(args.Entity))
            EnsureComp<WGPlayerBodyComponent>(args.Entity);
    }
}
