using Content.Server._Common.Consent;
using Content.Server._WG.Genitals;
using Content.Server._WG.Knotting.Components;
using Content.Server._WG.Wolfmed.Life;
using Content.Server.Administration.Managers;
using Content.Server.Carrying;
using Content.Server.Chat.Managers;
using Content.Server.EUI;
using Content.Shared._Common.Consent;
using Content.Shared._Onyx.Wounds;
using Content.Shared._WG.Genitals;
using Content.Shared._WG.Genitals.Components;
using Content.Shared._WG.Genitals.Prototypes;
using Content.Shared._WG.Genitals.Systems;
using Content.Shared._WG.Knotting;
using Content.Shared.Administration;
using Content.Shared.Administration.Logs;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Systems;
using Content.Shared.Chat;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Verbs;
using Robust.Shared.Network;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._WG.Knotting;

/// <summary>
/// Knotting: a consenting giver with a knotted shape, or a borg, links to a consenting receiver for a few minutes.
/// Both must have confirmed at spawn. Pulling apart early or a knockdown hurts both.
/// </summary>
public sealed partial class WGKnottingSystem : EntitySystem
{
    public static readonly ProtoId<ConsentTogglePrototype> KnotConsent = "WGKnotting";

    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IServerConsentManager _consentManager = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private GenitalConsentSystem _consent = default!;
    [Dependency] private GenitalsSystem _genitals = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PainSystem _pain = default!;
    [Dependency] private SharedArousalSystem _arousal = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedJointSystem _joints = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private WolfmedShutdownSystem _shutdown = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawned);
        // Broadcast: SharedUndergarmentStripSystem owns the directed (GenitalsComponent, GetVerbsEvent<Verb>) pair.
        SubscribeLocalEvent<GetVerbsEvent<Verb>>(OnGetVerbs);

        InitializeLink();
    }

    /// <summary>Offers the round's knotting confirmation to a player who spawned with the toggle on.</summary>
    private void OnPlayerSpawned(PlayerSpawnCompleteEvent args)
    {
        if (ShouldConfirm(args.Mob, args.Player.UserId))
            _eui.OpenEui(new WGKnotConsentEui(this, args.Mob), args.Player);
    }

    /// <summary>Whether a player spawning into this body is asked to confirm knotting: their saved toggles are on.</summary>
    public bool ShouldConfirm(EntityUid body, NetUserId user)
    {
        if (!_consent.AnatomyEnabled || !CanTakePart(body))
            return false;

        var toggles = _consentManager.GetPlayerConsentSettings(user).Toggles;
        return IsOn(toggles, _genitals.Settings.MasterConsent) && IsOn(toggles, KnotConsent);
    }

    private static bool IsOn(Dictionary<ProtoId<ConsentTogglePrototype>, string> toggles, ProtoId<ConsentTogglePrototype> id)
    {
        return toggles.TryGetValue(id, out var state) && state == "on";
    }

    /// <summary>Records the player's yes for the body they spawned in.</summary>
    public void Confirm(EntityUid body, ICommonSession player)
    {
        if (player.AttachedEntity != body || TerminatingOrDeleted(body))
            return;

        EnsureComp<WGKnotConfirmedComponent>(body);
        _adminLog.Add(LogType.Action, $"{ToPrettyString(body):player} confirmed knotting for this round");
    }

    /// <summary>A body that can ever take part: a borg, or an adult humanoid.</summary>
    public bool CanTakePart(EntityUid uid)
    {
        return HasComp<BorgChassisComponent>(uid) || _genitals.IsAdult(uid);
    }

    /// <summary>The giver qualifies: a borg, or an adult with a knotted shape whose arousal is Full.</summary>
    public bool CanGive(EntityUid giver)
    {
        if (HasComp<BorgChassisComponent>(giver))
            return true;

        return _genitals.IsAdult(giver)
               && TryComp<GenitalsComponent>(giver, out var genitals)
               && genitals.Penis is { Shape: { } shape }
               && _proto.TryIndex(shape, out GenitalShapePrototype? proto)
               && proto.Knotted
               && _arousal.GetState((giver, genitals)) == ArousalState.Full;
    }

    /// <summary>One party's half of the check: consent, confirmation, presence, alive and free.</summary>
    private bool PartyConsents(EntityUid uid)
    {
        return CanTakePart(uid)
               && _consent.HasMaster(uid)
               && _consent.HasStrictConsent(uid, KnotConsent)
               && HasComp<WGKnotConfirmedComponent>(uid)
               && _consent.IsActivelyPresent(uid)
               && _mobState.IsAlive(uid)
               && !HasComp<BeingCarriedComponent>(uid);
    }

    /// <summary>Whether the giver may knot the receiver now.</summary>
    public bool CanKnot(EntityUid giver, EntityUid receiver)
    {
        return giver != receiver
               && _consent.AnatomyEnabled
               && CanGive(giver)
               && (!HasComp<HumanoidAppearanceComponent>(receiver) || _genitals.IsAdult(receiver))
               && PartyConsents(giver)
               && PartyConsents(receiver)
               && !AreLinked(giver, receiver);
    }

    private void OnGetVerbs(GetVerbsEvent<Verb> args)
    {
        var user = args.User;
        var target = args.Target;

        if (user != target && args.CanAccess && args.CanInteract)
        {
            if (CanKnot(user, target))
            {
                args.Verbs.Add(new Verb
                {
                    Text = Loc.GetString("wg-knotting-verb-knot"),
                    Act = () => TryKnot(user, target),
                });
            }

            if (AreLinked(user, target))
            {
                args.Verbs.Add(new Verb
                {
                    Text = Loc.GetString("wg-knotting-verb-pull-apart"),
                    Message = Loc.GetString("wg-knotting-verb-pull-apart-message"),
                    Act = () => StartPullApart(user, target),
                });
            }
        }

        // Only admins with their own Adult content on see that a body is knotted.
        if (HasComp<WGKnottedComponent>(target)
            && TryComp<ActorComponent>(user, out var actor)
            && _admin.HasAdminFlag(actor.PlayerSession, AdminFlags.Admin)
            && _genitals.PlayerHasMaster(actor.PlayerSession.UserId))
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("wg-knotting-verb-admin-separate"),
                Message = Loc.GetString("wg-knotting-verb-admin-separate-message"),
                Category = VerbCategory.Admin,
                Act = () => AdminSeparate(user, target),
            });
        }
    }

    /// <summary>Starts the participant's pull-apart do-after.</summary>
    private void StartPullApart(EntityUid user, EntityUid partner)
    {
        var args = new DoAfterArgs(EntityManager, user, PullApartTime, new WGKnotPullApartDoAfterEvent(), user, target: partner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };

        if (!_doAfter.TryStartDoAfter(args))
            return;

        Tell(user, "wg-knotting-pull-apart-start-user");
        Tell(partner, "wg-knotting-pull-apart-start-partner", ("user", user));
    }

    private void OnPullApartDoAfter(Entity<WGKnottedComponent> ent, ref WGKnotPullApartDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } partner || !AreLinked(ent, partner))
            return;

        args.Handled = true;
        _adminLog.Add(LogType.Action, $"{ToPrettyString(ent):player} pulled apart their knot with {ToPrettyString(partner):player}");
        ForcedSeparation(ent, partner);
    }

    private void AdminSeparate(EntityUid admin, EntityUid target)
    {
        _adminLog.Add(LogType.Action, $"{ToPrettyString(admin):player} separated every knot of {ToPrettyString(target):player}");
        UnlinkAll(target, "wg-knotting-separated-admin");
    }

    /// <summary>Sends a knotting line to this body's player only, as a chat line. The Fluent text carries its own markup.</summary>
    private void Tell(EntityUid uid, string loc, params (string, object)[] args)
    {
        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        var wrapped = Loc.GetString(loc, args);
        var plain = FormattedMessage.RemoveMarkupPermissive(wrapped);
        _chat.ChatMessageToOne(ChatChannel.Emotes, plain, wrapped, EntityUid.Invalid, false, actor.PlayerSession.Channel);
    }
}
