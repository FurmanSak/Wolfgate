using Content.Server._WG.BankLedger;

namespace Content.Server._NF.Bank;

public sealed partial class BankSystem
{
    [Dependency] private WGBankLedgerSystem _wgLedger = default!;

    /// <summary>Records a change to the bank account of the character in a player's slot in its ledger (#1347).</summary>
    private void WgLedger(Guid user, int slot, long amount, long balanceAfter)
    {
        _wgLedger.Record(user, slot, amount, balanceAfter);
    }
}
