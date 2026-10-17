using System;
using System.Collections.Generic;

namespace SharedExpenseTrackerApp.Database.AppDbContextModels;

public partial class TblShareRecord
{
    public long Id { get; set; }

    public long SharedExpenseId { get; set; }

    public long UserId { get; set; }

    public decimal Amount { get; set; }

    public bool IsPaidFirst { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? SettledAt { get; set; }

    public long? ConfirmedByUserId { get; set; }

    public virtual TblUser? ConfirmedByUser { get; set; }

    public virtual TblSharedExpense SharedExpense { get; set; } = null!;

    public virtual TblUser User { get; set; } = null!;
}
