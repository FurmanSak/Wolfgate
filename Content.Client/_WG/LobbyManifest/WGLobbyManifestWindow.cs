using System.Linq;
using System.Numerics;
using Content.Shared._WG.LobbyManifest;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._WG.LobbyManifest;

/// <summary>
/// The lobby's crew manifest (#1432), laid out like the ghost warp menu: a search bar over a scrolling list, here of
/// name and role only, grouped by faction and ordered from the highest role down.
/// </summary>
public sealed class WGLobbyManifestWindow : DefaultWindow
{
    private readonly LineEdit _search;
    private readonly BoxContainer _list;
    private WGLobbyManifestEvent? _manifest;

    public WGLobbyManifestWindow()
    {
        Title = Loc.GetString("wg-lobby-manifest-title");
        MinSize = new Vector2(450, 450);
        SetSize = new Vector2(450, 450);

        _search = new LineEdit
        {
            PlaceHolder = Loc.GetString("wg-lobby-manifest-search"),
            HorizontalExpand = true,
            Margin = new Thickness(0, 4),
        };
        _search.OnTextChanged += _ => Populate();

        _list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5 };
        var scroll = new ScrollContainer { VerticalExpand = true, HorizontalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_list);

        var column = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true };
        column.AddChild(_search);
        column.AddChild(scroll);
        Contents.AddChild(column);
    }

    /// <summary>Shows the manifest the server sent.</summary>
    public void Update(WGLobbyManifestEvent manifest)
    {
        _manifest = manifest;
        Populate();
    }

    private void Populate()
    {
        _list.RemoveAllChildren();
        if (_manifest is not { } manifest || !manifest.Started || manifest.Entries.Count == 0)
        {
            _list.AddChild(new Label
            {
                Text = Loc.GetString(_manifest is { Started: true } ? "wg-lobby-manifest-empty" : "wg-lobby-manifest-not-started"),
                HorizontalAlignment = HAlignment.Center,
            });
            return;
        }

        var search = _search.Text;
        var shown = manifest.Entries
            .Where(e => search.Length == 0
                || e.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || e.Role.Contains(search, StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => e.Faction)
            .OrderBy(g => g.Key, StringComparer.CurrentCulture);

        foreach (var faction in shown)
        {
            _list.AddChild(new Label { Text = faction.Key, StyleClasses = { "LabelHeading" }, Margin = new Thickness(0, 6, 0, 0) });
            foreach (var entry in faction.OrderByDescending(e => e.Rank).ThenBy(e => e.Name, StringComparer.CurrentCulture))
            {
                _list.AddChild(new Button
                {
                    Text = Loc.GetString("wg-lobby-manifest-entry", ("name", entry.Name), ("role", entry.Role)),
                    TextAlign = Label.AlignMode.Right,
                    HorizontalAlignment = HAlignment.Center,
                    MinSize = new Vector2(340, 20),
                    ClipText = true,
                    Disabled = true,
                });
            }
        }
    }
}
