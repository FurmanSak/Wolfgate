using Content.Shared._WG.BankLedger;

namespace Content.Client._WG.BankLedger;

/// <summary>Opens the bank ledger from the PDA balance and fills it from the server (#1347).</summary>
public sealed class WGBankLedgerSystem : EntitySystem
{
    private WGBankLedgerWindow? _window;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<WGBankLedgerEvent>(OnLedger);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _window?.Close();
    }

    /// <summary>Opens the ledger, or brings it forward, and asks for the newest rows.</summary>
    public void Open()
    {
        if (_window == null)
        {
            _window = new WGBankLedgerWindow();
            _window.OnClose += () => _window = null;
            _window.OpenCentered();
        }
        else
        {
            _window.MoveToFront();
        }

        RaiseNetworkEvent(new WGBankLedgerRequestEvent());
    }

    private void OnLedger(WGBankLedgerEvent ev)
    {
        _window?.Update(ev);
    }
}
