using System.Linq;
using Content.Shared._WG.Companies;
using Robust.Shared.Player;

namespace Content.Server._WG.Companies;

public sealed partial class WGCompanySystem
{
    /// <summary>Labels payroll deposits in the bank ledger (#1347).</summary>
    [Dependency] private Content.Server._WG.BankLedger.WGBankLedgerSystem _bankLedger = default!;

    /// <summary>
    /// The company ledger as the company window shows it to the session's character, for the PDA (#1347): every row for
    /// ranks that may withdraw or edit ranks, else only their own. Null when the character is in no company.
    /// </summary>
    public List<WGCompanyLedgerEntry>? LedgerFor(ICommonSession session)
    {
        if (CurrentCharacter(session) is not { } character
            || CompanyOf(character.ProfileId) is not { } company
            || !company.Members.TryGetValue(character.ProfileId, out var you))
            return null;

        var sees = (Permissions(company, you) & (WGCompanyPermissions.Withdraw | WGCompanyPermissions.EditRanks)) != 0;
        return company.Ledger.Where(entry => sees || entry.ActorProfileId == you.Profile)
            .Take(WGCompanyPolicy.LedgerPage)
            .Select(entry => new WGCompanyLedgerEntry(entry.Time, (WGCompanyLedgerKind) entry.Kind, entry.Amount,
                entry.BalanceAfter, entry.ActorName, entry.Note))
            .ToList();
    }
}
