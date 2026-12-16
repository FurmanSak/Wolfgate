#nullable enable
using System.Reflection;
using Content.Server._WG.Contracts;
using Content.Shared._WG.Contracts;
using Content.Shared.Construction;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._WG.Contracts;

/// <summary>
/// A supply line asking for a machine's flatpack takes one a flatpacker made, which is a base flatpack set to the machine,
/// as well as the machine's own flatpack prototype; not one of another machine, nor salvaged hardware.
/// </summary>
[TestFixture]
[TestOf(typeof(WGContractSystem))]
public sealed class ContractFlatpackGoodsTest
{
    [Test]
    public async Task FlatpackerFlatpacksFillTheirLine()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var contracts = entMan.System<WGContractSystem>();
        var flatpacks = entMan.System<SharedFlatpackSystem>();
        var matches = typeof(WGContractSystem).GetMethod("Matches", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var thrusters = new WGContractGoods { Entity = "ThrusterFlatpack" };

        await server.WaitAssertion(() =>
        {
            int Count(EntityUid uid) => (int) matches.Invoke(contracts, new object[] { thrusters, uid })!;

            EntityUid Pack(string flatpack, string machine)
            {
                var uid = entMan.SpawnEntity(flatpack, map.GridCoords);
                flatpacks.SetupSalvagedFlatpack(uid, machine, "flatpack", "flatpack");
                return uid;
            }

            Assert.Multiple(() =>
            {
                Assert.That(Count(entMan.SpawnEntity("ThrusterFlatpack", map.GridCoords)), Is.EqualTo(1),
                    "The line refused its own flatpack prototype.");
                Assert.That(Count(Pack("BaseFlatpack", "Thruster")), Is.EqualTo(1),
                    "The line refused a thruster flatpack from a flatpacker.");
                Assert.That(Count(Pack("BaseFlatpack", "Gyroscope")), Is.Zero,
                    "The line took a gyroscope flatpack for a thruster.");
                Assert.That(Count(Pack("WGSalvagedFlatpack", "Thruster")), Is.Zero,
                    "The line took a salvaged thruster.");
            });
        });

        await pair.CleanReturnAsync();
    }
}
