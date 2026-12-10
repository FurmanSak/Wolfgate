using System.Collections.Generic;
using System.Linq;
using Content.Server._WG.Construction;
using Content.Server.Cargo.Systems;
using Content.Shared._NF.Bank.Components;
using Content.Shared.Construction.Components;
using Content.Shared.VendingMachines;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._WG.Construction;

/// <summary>Flatpacks sell for a share of their machine's price (#416), and never for more than a vendor charges.</summary>
[TestFixture]
[TestOf(typeof(WGFlatpackPriceSystem))]
public sealed class WGFlatpackResaleTest
{
    private const float Share = 0.8f;

    [Test]
    public async Task FlatpackSellsForItsMachineShare()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var pricing = server.System<PricingSystem>();
            var flatpack = server.EntMan.SpawnEntity("MaterialSiloFlatpack", map.GridCoords);
            var machine = server.EntMan.GetComponent<FlatpackComponent>(flatpack).Entity;
            Assert.That(machine, Is.Not.Null, "The silo flatpack builds nothing.");

            var machinePrice = pricing.GetEstimatedPrice(server.ProtoMan.Index(machine!.Value));
            Assert.That(pricing.GetPrice(flatpack), Is.EqualTo(machinePrice * Share).Within(0.01),
                "A flatpack should sell for 80% of its machine's estimated price.");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NoVendorSellsAFlatpackBelowItsResale()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var pricing = server.System<PricingSystem>();
            var resale = server.System<WGFlatpackPriceSystem>();
            var factory = server.EntMan.ComponentFactory;
            var failures = new List<string>();

            foreach (var vendor in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (vendor.Abstract
                    || !vendor.TryGetComponent<VendingMachineComponent>(out var vending, factory)
                    || !vending.RequiresCash
                    || !server.ProtoMan.TryIndex<VendingMachineInventoryPrototype>(vending.PackPrototypeId, out var inventory))
                    continue;

                var mod = vendor.TryGetComponent<MarketModifierComponent>(out var modifier, factory) ? modifier.Mod : 1f;
                foreach (var id in inventory.StartingInventory.Keys)
                {
                    var item = server.ProtoMan.Index<EntityPrototype>(id);
                    if (!item.TryGetComponent<FlatpackComponent>(out var flatpack, factory)
                        || resale.ResalePrice(item, flatpack, Share) is not { } sells)
                        continue;

                    var estimate = pricing.GetEstimatedPrice(item);
                    var vendPrice = pricing.GetEstimatedVendPrice(item);
                    var buys = vendPrice > 0 ? vendPrice : (estimate == 0 ? 20 : estimate) * mod;
                    if (sells > buys)
                        failures.Add($"{vendor.ID} sells {id} for {buys:0}, which resells for {sells:0}");
                }
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures.Distinct()));
        });

        await pair.CleanReturnAsync();
    }
}
