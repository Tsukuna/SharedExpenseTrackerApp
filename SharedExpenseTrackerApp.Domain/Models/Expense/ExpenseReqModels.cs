namespace SharedExpenseTrackerApp.Domain.Models.Expense;

/// <summary>Request model for creating a shared expense.</summary>
public class CreateSharedExpenseReqModel
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? Category { get; set; }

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

    /// <summary>
    /// Optional partial or full treat amount covered by the payer.
    /// The remaining (Amount - TreatedAmount) is split among sharers.
    /// </summary>
    public decimal? TreatedAmount { get; set; }
}

/// <summary>Request model for updating an existing shared expense.</summary>
public class UpdateSharedExpenseReqModel
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? Category { get; set; }
    public decimal Amount { get; set; }
    public long PaidByUserId { get; set; }
    public List<long>? ShareAmongUserIds { get; set; }
    public bool ExcludePayerFromShare { get; set; } = false;
    public decimal? TreatedAmount { get; set; }
}

/// <summary>Request model for settling a share record (cash handover).</summary>
public class SettleShareReqModel
{
    /// <summary>The share record ID to mark as SETTLED.</summary>
    public long ShareRecordId { get; set; }
}

/// <summary>Request model for filtering and paginating expenses in a list.</summary>
public class ExpenseListFilterReqModel
{
    public long ListId { get; set; }
    public string? Status { get; set; } = "all"; // all, unsettled, settled
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
