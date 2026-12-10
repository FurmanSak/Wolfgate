using Content.Server._WG.Construction;
using Content.Server.Cargo.Systems;
using Content.Shared._Mono.VendingMachine;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WG.Construction;

/// <summary>
/// A bought flatpack resells for 80% of what was paid, so reselling never profits; any other flatpack keeps its
/// normal price (#416).
/// </summary>
[TestFixture]
[TestOf(typeof(WGFlatpackPriceSystem))]
public sealed class WGFlatpackResaleTest
{
    private const string Flatpack = "WeaponTurretPinholeFlatpack";

    [Test]
    public async Task BoughtFlatpackResellsForEightyPercent()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var pricing = server.System<PricingSystem>();
            var found = server.EntMan.SpawnEntity(Flatpack, map.GridCoords);
            Assert.That(server.System<WGFlatpackPriceSystem>().ResalePrice(found), Is.Null,
                "A flatpack nobody bought should keep its normal price.");
            Assert.That(pricing.GetPrice(found), Is.LessThan(10000), "A found Pinhole flatpack shouldn't be priced like the turret.");

            var bought = server.EntMan.SpawnEntity(Flatpack, map.GridCoords);
            server.EntMan.AddComponent<VendingMachinePurchaseComponent>(bought).OriginalPurchasePrice = 750;
            Assert.That(pricing.GetPrice(bought), Is.EqualTo(600).Within(0.01), "A bought flatpack should resell for 80% of what was paid.");
        });

        await pair.CleanReturnAsync();
    }
}
