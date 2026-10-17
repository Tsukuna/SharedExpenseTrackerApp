namespace SharedExpenseTrackerApp.Domain.Models.Expense;

/// <summary>Request model for creating a shared expense.</summary>
public class CreateSharedExpenseReqModel
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }

    /// <summary>Total cost of this expense.</summary>
    public decimal Amount { get; set; }

    /// <summary>UserId of the member who paid first (the payer).</summary>
    public long PaidByUserId { get; set; }

    /// <summary>
    /// List of UserIds who share this expense.
    /// If empty or null, all group members are included by default.
    /// </summary>
    public List<long>? ShareAmongUserIds { get; set; }

    /// <summary>
    /// When true, the payer treats others and is NOT included in the split.
    /// Defaults to false (payer is also a participant).
    /// </summary>
    public bool ExcludePayerFromShare { get; set; } = false;
}

/// <summary>Request model for settling a share record (cash handover).</summary>
public class SettleShareReqModel
{
    /// <summary>The share record ID to mark as SETTLED.</summary>
    public long ShareRecordId { get; set; }
}
