using Content.Server._WG.NpcCrew;
using Content.Shared.Mind;
using Content.Shared.Players;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WG.NpcCrew;

/// <summary>
/// A body a player has been in is marked for the crew monitor and keeps the mark after they leave it; a body no one has
/// played is not (#626).
/// </summary>
[TestFixture]
[TestOf(typeof(WGPlayerBodySystem))]
public sealed class WGPlayerBodyTest
{
    [Test]
    public async Task OnlyPlayedBodiesAreMarked()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var minds = entMan.System<SharedMindSystem>();
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.GetSessionById(pair.Client.Session!.UserId);
        var played = EntityUid.Invalid;
        var npc = EntityUid.Invalid;

        await server.WaitPost(() =>
        {
            minds.WipeMind(session.ContentData()?.Mind);
            played = entMan.SpawnEntity("MobHuman", map.GridCoords);
            npc = entMan.SpawnEntity("MobHuman", map.GridCoords);
            minds.TransferTo(minds.CreateMind(session.UserId).Owner, played);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<WGPlayerBodyComponent>(played), "A played body should be marked.");
            Assert.That(entMan.HasComponent<WGPlayerBodyComponent>(npc), Is.False, "A body no one has played shouldn't be.");
        });

        // Leaving the body keeps the mark, as a ghost or a disconnect would.
        await server.WaitPost(() => minds.WipeMind(session.ContentData()?.Mind));
        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
            Assert.That(entMan.HasComponent<WGPlayerBodyComponent>(played), "The mark should stay after the player leaves."));

        await pair.CleanReturnAsync();
    }
}
