using Content.Client.UserInterface.Systems.Chat;
using Content.Shared._WG.Audio.InternetSound;
using Content.Shared.Chat;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client._WG.Audio.InternetSound;

/// <summary>
/// Puts a line in chat for each song the player starts hearing, with a link to where it comes from (#396). The link
/// runs <see cref="InternetSoundLinkCommand"/>, which opens only a link the server sent, after asking.
/// </summary>
public sealed class InternetSoundLinkSystem : EntitySystem
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    /// <summary>Links the server has sent this round, by song.</summary>
    private readonly Dictionary<int, (string Title, string Url)> _links = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<InternetSoundLinkEvent>(OnLink);
    }

    /// <summary>The link the server sent for a song, if any.</summary>
    public bool TryGetLink(int id, out string title, out string url)
    {
        title = string.Empty;
        url = string.Empty;
        if (!_links.TryGetValue(id, out var link))
            return false;

        (title, url) = link;
        return true;
    }

    private void OnLink(InternetSoundLinkEvent ev)
    {
        if (!Uri.TryCreate(ev.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return;

        var first = _links.TryAdd(ev.Id, (ev.Title, uri.AbsoluteUri));
        if (!first)
            return;

        var title = FormattedMessage.EscapeText(ev.Title);
        var open = FormattedMessage.EscapeText(Loc.GetString("wg-internet-sound-link-open"));
        var line = Loc.GetString("wg-internet-sound-link-line", ("title", title))
                   + $" [cmdlink=\"{open}\" command=\"{InternetSoundLinkCommand.Name} {ev.Id}\"]";

        _ui.GetUIController<ChatUIController>()
            .ProcessChatMessage(new ChatMessage(ChatChannel.Server, ev.Title, line, NetEntity.Invalid, null), speechBubble: false);
    }
}
