namespace Arkki.Samples.Report;

/// <summary>One entry of an account: its date, what it was, and the amount as the application formats it.</summary>
public sealed record StatementEntry(DateOnly Date, string Text, decimal Amount);

/// <summary>One account of the statement, with its entries.</summary>
public sealed record StatementAccount(string Name, IReadOnlyList<StatementEntry> Entries)
{
    /// <summary>The sum of the account's entries.</summary>
    public decimal Balance => Entries.Sum(e => e.Amount);
}

/// <summary>An account statement: who it is for, the period, and the accounts.</summary>
public sealed record Statement(
    string Number, string Customer, string Street, string City, string CustomerNumber, string Period,
    IReadOnlyList<StatementAccount> Accounts);
