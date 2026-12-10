using System.Globalization;
using System.Numerics;
using Content.Shared._WG.BankLedger;
using Content.Shared._WG.Companies;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._WG.BankLedger;

/// <summary>
/// The bank ledger the PDA balance opens (#1347): the character's own account on one tab, and their company's ledger on
/// another while they are in one.
/// </summary>
public sealed class WGBankLedgerWindow : DefaultWindow
{
    private static readonly Color In = Color.FromHex("#7FD67F");
    private static readonly Color Out = Color.FromHex("#E07C6C");

    private readonly TabContainer _tabs = new() { VerticalExpand = true };
    private readonly BoxContainer _personal = Column();
    private readonly BoxContainer _company = Column();

    public WGBankLedgerWindow()
    {
        Title = Loc.GetString("wg-bank-ledger-title");
        MinSize = new Vector2(480, 360);
        SetSize = new Vector2(520, 420);

        _tabs.AddChild(Scroll(_personal));
        _tabs.AddChild(Scroll(_company));
        TabContainer.SetTabTitle(_tabs.GetChild(0), Loc.GetString("wg-bank-ledger-personal"));
        TabContainer.SetTabTitle(_tabs.GetChild(1), Loc.GetString("wg-bank-ledger-company"));
        Contents.AddChild(_tabs);

        _personal.AddChild(new Label { Text = Loc.GetString("wg-bank-ledger-loading") });
        _tabs.SetTabVisible(1, false);
    }

    /// <summary>Shows the rows the server sent.</summary>
    public void Update(WGBankLedgerEvent ledger)
    {
        _personal.RemoveAllChildren();
        if (ledger.Personal.Count == 0)
            _personal.AddChild(new Label { Text = Loc.GetString("wg-bank-ledger-empty") });

        foreach (var row in ledger.Personal)
        {
            var what = Loc.GetString("wg-bank-ledger-kind-" + row.Kind.ToString().ToLowerInvariant());
            if (row.Note.Length > 0)
                what = Loc.GetString("wg-bank-ledger-kind-note", ("kind", what), ("note", row.Note));
            _personal.AddChild(Row(row.Time, what, row.Amount, row.BalanceAfter));
        }

        _tabs.SetTabVisible(1, ledger.Company != null);
        _company.RemoveAllChildren();
        if (ledger.Company is not { } company)
            return;

        if (company.Count == 0)
            _company.AddChild(new Label { Text = Loc.GetString("wg-bank-ledger-empty") });

        foreach (var entry in company)
        {
            var what = Loc.GetString("wg-company-ledger-kind-" + entry.Kind.ToString().ToLowerInvariant());
            var who = entry.Actor.Length > 0 ? entry.Actor : entry.Note;
            if (who.Length > 0)
                what = Loc.GetString("wg-bank-ledger-kind-note", ("kind", what), ("note", who));
            _company.AddChild(Row(entry.Time, what, entry.Amount, entry.BalanceAfter));
        }
    }

    private static Control Row(DateTime time, string what, long amount, long balance)
    {
        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
        row.AddChild(new Label
        {
            Text = time.ToLocalTime().ToString("dd MMM HH:mm", CultureInfo.CurrentCulture),
            MinWidth = 95,
            FontColorOverride = Color.Gray,
        });
        row.AddChild(new Label { Text = what, HorizontalExpand = true, ClipText = true });
        row.AddChild(new Label
        {
            Text = (amount > 0 ? "+" : string.Empty) + amount.ToString("N0", CultureInfo.CurrentCulture),
            MinWidth = 80,
            Align = Label.AlignMode.Right,
            FontColorOverride = amount >= 0 ? In : Out,
        });
        row.AddChild(new Label
        {
            Text = balance.ToString("N0", CultureInfo.CurrentCulture),
            MinWidth = 90,
            Align = Label.AlignMode.Right,
        });
        return row;
    }

    private static BoxContainer Column()
    {
        return new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2, Margin = new Thickness(4) };
    }

    private static ScrollContainer Scroll(Control content)
    {
        var scroll = new ScrollContainer { HScrollEnabled = false, VerticalExpand = true };
        scroll.AddChild(content);
        return scroll;
    }
}
