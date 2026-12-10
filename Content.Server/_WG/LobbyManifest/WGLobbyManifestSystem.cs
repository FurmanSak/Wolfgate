using Content.Server.GameTicking;
using Content.Shared._Mono.Company;
using Content.Shared._WG.FactionLock;
using Content.Shared._WG.LobbyManifest;
using Content.Shared._WG.NpcCrew;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._WG.LobbyManifest;

/// <summary>
/// Answers the lobby's crew manifest (#1432): every character a player has in the round, by name, role and faction.
/// NPCs, ghosts and admin observers are left out, and so is where anyone is or what they are doing.
/// </summary>
public sealed class WGLobbyManifestSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedJobSystem _jobs = default!;

    /// <summary>How often one player may ask, so an open window can't be used to load the server.</summary>
    private static readonly TimeSpan RequestCooldown = TimeSpan.FromSeconds(2);

    private readonly Dictionary<NetUserId, TimeSpan> _nextRequest = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<WGLobbyManifestRequestEvent>(OnRequest);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _nextRequest.Clear());
    }

    private void OnRequest(WGLobbyManifestRequestEvent ev, EntitySessionEventArgs args)
    {
        var user = args.SenderSession.UserId;
        if (_nextRequest.TryGetValue(user, out var next) && _timing.RealTime < next)
            return;

        _nextRequest[user] = _timing.RealTime + RequestCooldown;
        var started = _ticker.RunLevel != GameRunLevel.PreRoundLobby;
        RaiseNetworkEvent(new WGLobbyManifestEvent(started ? Entries() : new List<WGLobbyManifestEntry>(), started),
            args.SenderSession.Channel);
    }

    /// <summary>The manifest: one entry per player-owned character body, disconnected players included.</summary>
    public List<WGLobbyManifestEntry> Entries()
    {
        var entries = new List<WGLobbyManifestEntry>();
        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var mindId, out var mind))
        {
            if (mind.UserId == null
                || mind.OwnedEntity is not { } body
                || !HasComp<MobStateComponent>(body)
                || HasComp<GhostComponent>(body))
                continue;

            var role = Loc.GetString("wg-lobby-manifest-unknown-role");
            var rank = int.MinValue;
            if (_jobs.MindTryGetJob(mindId, out var job))
            {
                role = job.LocalizedName;
                rank = job.RealDisplayWeight;
            }

            if (_idCard.TryFindIdCard(body, out var card) && !string.IsNullOrWhiteSpace(card.Comp.LocalizedJobTitle))
                role = card.Comp.LocalizedJobTitle;

            entries.Add(new WGLobbyManifestEntry(Name(body), role, FactionName(body), rank));
        }

        return entries;
    }

    /// <summary>The display name of the body's faction, or the Vagrant label for none.</summary>
    private string FactionName(EntityUid body)
    {
        var faction = WGCompanyFamily.Of(CompOrNull<CompanyComponent>(body)?.CompanyName.Id);
        return faction.Length == 0
            ? Loc.GetString("wg-lobby-manifest-vagrant")
            : WGFactionLockPolicy.DisplayName(faction, _prototype);
    }
}
