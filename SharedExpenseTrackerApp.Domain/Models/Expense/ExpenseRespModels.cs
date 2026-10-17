namespace SharedExpenseTrackerApp.Domain.Models.Expense;

/// <summary>Response model for a shared expense with all its share records.</summary>
public class SharedExpenseRespModel
{
    public long Id { get; set; }
    public long ExpenseListId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public decimal Amount { get; set; }
    public decimal SharePerPerson { get; set; }

    /// <summary>UserId of the person who paid upfront.</summary>
    public long PaidByUserId { get; set; }
    public string PaidByUserName { get; set; } = null!;

    public bool ExcludePayerFromShare { get; set; }
    public long CreatedUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Individual share/settlement records for each participant.</summary>
    public List<ShareRecordRespModel> ShareRecords { get; set; } = new();
}

/// <summary>Response model for a single participant's share record.</summary>
public class ShareRecordRespModel
{
    public long Id { get; set; }
    public long SharedExpenseId { get; set; }
    public long UserId { get; set; }
    public string UserFullName { get; set; } = null!;
    public decimal Amount { get; set; }

    /// <summary>True if this user is the payer (paid upfront).</summary>
    public bool IsPaidFirst { get; set; }

    /// <summary>REMAINING | SETTLED | PAID</summary>
    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime? SettledAt { get; set; }
}

/// <summary>Summary of remaining balances in a list.</summary>
public class ExpenseSummaryRespModel
{
    public int TotalExpenseCount { get; set; }
    public decimal TotalAmount { get; set; }
    public int RemainingShareCount { get; set; }
    public decimal TotalRemainingAmount { get; set; }
    public List<SharedExpenseRespModel> Expenses { get; set; } = new();
}
