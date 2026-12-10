using Content.Server._WG.Drydock;
using Content.Server.Cargo.Systems;
using Content.Shared._Mono.VendingMachine;
using Content.Shared._WG.Construction;
using Content.Shared.Construction.Components;
using Robust.Shared.Configuration;

namespace Content.Server._WG.Construction;

/// <summary>
/// A flatpack bought from a vending machine, a trader or a bulk cargo order sells for a share of what was paid for it
/// (#416), so buying one to sell it back always loses money. Every other flatpack, such as one found or made with a
/// flatpacker, keeps its normal price. Salvaged hardware keeps the drydock's own resale share.
/// </summary>
public sealed class WGFlatpackPriceSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FlatpackComponent, PriceCalculationEvent>(OnPrice);
    }

    private void OnPrice(Entity<FlatpackComponent> ent, ref PriceCalculationEvent args)
    {
        if (args.Handled
            || HasComp<WGSalvagedHardwareComponent>(ent)
            || ResalePrice(ent) is not { } price)
            return;

        args.Price = price;
        args.Handled = true;
    }

    /// <summary>What a bought flatpack resells for, or null for one nobody bought, which keeps its normal price.</summary>
    public double? ResalePrice(EntityUid flatpack)
    {
        var share = _cfg.GetCVar(WGConstructionCVars.FlatpackResaleShare);
        if (share <= 0f || !TryComp<VendingMachinePurchaseComponent>(flatpack, out var purchase))
            return null;

        return Math.Max(0, purchase.OriginalPurchasePrice * share);
    }
}
