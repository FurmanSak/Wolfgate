using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WG.TennisBall;

/// <summary>The tennis ball goes in the mouth, which is the mask slot, of crew and pets alike (QOL 505).</summary>
[TestFixture]
public sealed class WGTennisBallTest
{
    [Test]
    [TestCase("MobHuman")]
    [TestCase("MobVulpkanin")]
    [TestCase("MobCorgi")]
    public async Task FitsInTheMouth(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var inventory = server.System<InventorySystem>();
            var wearer = server.EntMan.SpawnEntity(mob, map.GridCoords);
            var ball = server.EntMan.SpawnEntity("WGTennisBall", map.GridCoords);

            Assert.That(inventory.TryEquip(wearer, ball, "mask", silent: true), $"{mob} should hold a tennis ball in its mouth.");
            Assert.That(inventory.TryGetSlotEntity(wearer, "mask", out var held) && held == ball);
        });

        await pair.CleanReturnAsync();
    }
}
