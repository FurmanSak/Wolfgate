#nullable enable
using Content.Server._NF.Bank;
using Content.Server._NF.Shipyard.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared._NF.Bank.Components;
using Content.Shared._NF.Shipyard;
using Content.Shared._NF.Shipyard.Components;
using Content.Shared._NF.Shipyard.Prototypes;
using Content.Shared._WG.ShipAccess;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.StationRecords;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._WG.Shipyard;

/// <summary>
/// A ship bought with a card that has no crew record, such as an agent ID from the uplink, keys its doors to that
/// card: the purchase writes the card a record on the ship's station.
/// </summary>
[TestFixture]
[TestOf(typeof(ShipyardSystem))]
public sealed class AgentIdShipPurchaseTest
{
    private const string VesselProto = "Guppy";
    private const string AgentCard = "AgentIDCard";

    [Test]
    public async Task AgentIdBecomesOwnerKey()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var session = server.PlayerMan.GetSessionById(pair.Client.Session!.UserId);

        var console = EntityUid.Invalid;
        var customer = EntityUid.Invalid;
        var agentCard = EntityUid.Invalid;

        await server.WaitPost(() =>
        {
            (console, customer, var slotted) = IronmanShipPurchaseTest.SpawnShipyard(entMan, map, session);

            var slots = entMan.System<ItemSlotsSystem>();
            Assert.That(slots.TryEject(console, ShipyardConsoleComponent.TargetIdCardSlotId, null, out _), Is.True);
            entMan.DeleteEntity(slotted);

            agentCard = entMan.SpawnEntity(AgentCard, new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f));
            Assert.That(slots.TryInsert(console, ShipyardConsoleComponent.TargetIdCardSlotId, agentCard, null), Is.True);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<StationRecordKeyStorageComponent>(agentCard).Key, Is.Null,
                "A fresh agent ID should start without a crew record.");

            var price = server.ResolveDependency<IPrototypeManager>().Index<VesselPrototype>(VesselProto).Price;
            var bank = entMan.EnsureComponent<BankAccountComponent>(customer);
            if (bank.Balance < price)
                Assert.That(entMan.System<BankSystem>().TryBankDeposit(customer, price, tax: false), Is.True, "Could not fund the account.");

            IronmanShipPurchaseTest.OpenListing(entMan, console, customer);
            IronmanShipPurchaseTest.Purchase(entMan, console, customer);

            Assert.That(entMan.TryGetComponent<ShuttleDeedComponent>(agentCard, out var deed), Is.True, "The sale should have gone through.");
            Assert.That(entMan.GetComponent<StationRecordKeyStorageComponent>(agentCard).Key, Is.Not.Null,
                "The agent ID should have been given a crew record.");
            Assert.That(entMan.System<WGShipAccessSystem>().TryGetKey(agentCard, out _), Is.True,
                "The agent ID's record should be one a door can be keyed to.");
            Assert.That(entMan.System<StationRecordsSystem>()
                    .TryGetRecord<GeneralStationRecord>(entMan.GetComponent<StationRecordKeyStorageComponent>(agentCard).Key!.Value, out _),
                Is.True);
            Assert.That(deed!.ShuttleUid, Is.Not.Null);
        });

        // Owner keys are rechecked every two seconds.
        await pair.RunTicksSync(200);

        await server.WaitAssertion(() =>
        {
            var shipAccess = entMan.System<WGShipAccessSystem>();
            var grid = entMan.GetComponent<ShuttleDeedComponent>(agentCard).ShuttleUid!.Value;
            Assert.That(shipAccess.TryGetKey(agentCard, out var key), Is.True);
            Assert.That(entMan.GetComponent<WGShipAccessComponent>(grid).OwnerKeys, Does.Contain(key),
                "The agent ID should open the ship it bought.");
        });

        await pair.CleanReturnAsync();
    }
}
