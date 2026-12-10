using Content.Server._WG.Drydock;
using Content.Server.Cargo.Systems;
using Content.Shared._NF.Bank.Components;
using Content.Shared._WG.Construction;
using Content.Shared._WG.Traders;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Construction.Components;
using Content.Shared.VendingMachines;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server._WG.Construction;

/// <summary>
/// A flatpack sells for a share of the estimated price of the machine it builds, without its board or parts (#416),
/// but never for more than the cheapest vendor, trader or cargo console sells that flatpack for, so buying one to
/// sell it back loses money. Salvaged hardware keeps the drydock's own resale share.
/// </summary>
public sealed class WGFlatpackPriceSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    /// <summary>The cheapest anyone sells each flatpack for, built on first use.</summary>
    private Dictionary<string, double>? _cheapestBuy;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FlatpackComponent, PriceCalculationEvent>(OnPrice);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ => _cheapestBuy = null);
    }

    private void OnPrice(Entity<FlatpackComponent> ent, ref PriceCalculationEvent args)
    {
        if (args.Handled || HasComp<WGSalvagedHardwareComponent>(ent))
            return;

        if (MetaData(ent).EntityPrototype is not { } own
            || ResalePrice(own, ent.Comp, _cfg.GetCVar(WGConstructionCVars.FlatpackResaleShare)) is not { } price)
            return;

        args.Price = price;
        args.Handled = true;
    }

    /// <summary>
    /// What a flatpack sells for: its share of the machine's estimated price, or its own price if that is higher,
    /// capped at the cheapest price it is sold for. Null when the share is off or the flatpack builds nothing priced.
    /// </summary>
    public double? ResalePrice(EntityPrototype flatpackProto, FlatpackComponent flatpack, float share)
    {
        if (share <= 0f || flatpack.Entity is not { } built || !_prototype.TryIndex(built, out var machine))
            return null;

        var price = _pricing.GetEstimatedPrice(machine) * share;
        if (price <= 0)
            return null;

        var own = _pricing.GetEstimatedPrice(flatpackProto);
        price = Math.Max(price, own);
        if (CheapestBuy().TryGetValue(flatpackProto.ID, out var cheapest))
            price = Math.Min(price, Math.Max(cheapest, own));

        return price;
    }

    /// <summary>The cheapest price each flatpack is sold for by a cash vendor, a trader or a cargo console.</summary>
    private Dictionary<string, double> CheapestBuy()
    {
        if (_cheapestBuy != null)
            return _cheapestBuy;

        _cheapestBuy = new Dictionary<string, double>();
        var factory = EntityManager.ComponentFactory;

        foreach (var proto in _prototype.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.Abstract)
                continue;

            if (proto.TryGetComponent<VendingMachineComponent>(out var vending, factory) && vending.RequiresCash)
                AddVendor(proto, 1f);

            if (proto.TryGetComponent<TraderShopComponent>(out var shop, factory))
            {
                foreach (var vendor in shop.Vendors)
                {
                    if (_prototype.TryIndex(vendor, out var vendorProto))
                        AddVendor(vendorProto, MathF.Max(0f, shop.PriceMultiplier));
                }
            }
        }

        foreach (var product in _prototype.EnumeratePrototypes<CargoProductPrototype>())
        {
            if (_prototype.TryIndex(product.Product, out var item) && item.TryGetComponent<FlatpackComponent>(out _, factory))
                Offer(item.ID, product.Cost);
        }

        return _cheapestBuy;
    }

    /// <summary>Records what a vending machine prototype charges for each flatpack it stocks, times a discount.</summary>
    private void AddVendor(EntityPrototype vendor, float discount)
    {
        var factory = EntityManager.ComponentFactory;
        if (!vendor.TryGetComponent<VendingMachineComponent>(out var vending, factory)
            || !_prototype.TryIndex<VendingMachineInventoryPrototype>(vending.PackPrototypeId, out var inventory))
            return;

        var mod = vendor.TryGetComponent<MarketModifierComponent>(out var modifier, factory) ? modifier.Mod : 1f;
        foreach (var id in inventory.StartingInventory.Keys)
        {
            if (!_prototype.TryIndex<EntityPrototype>(id, out var item) || !item.TryGetComponent<FlatpackComponent>(out _, factory))
                continue;

            var estimate = _pricing.GetEstimatedPrice(item);
            var vendPrice = _pricing.GetEstimatedVendPrice(item);
            var price = vendPrice > 0 ? vendPrice : (estimate == 0 ? 20 : estimate) * mod;
            Offer(id, price * discount);
        }
    }

    private void Offer(string id, double price)
    {
        if (!_cheapestBuy!.TryGetValue(id, out var cheapest) || price < cheapest)
            _cheapestBuy[id] = price;
    }
}
