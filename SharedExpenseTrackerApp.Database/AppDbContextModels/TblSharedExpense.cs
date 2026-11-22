using System;
using System.Collections.Generic;

namespace SharedExpenseTrackerApp.Database.AppDbContextModels;

public partial class TblSharedExpense
{
    public long Id { get; set; }

    public long ExpenseListId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Category { get; set; }

    public decimal Amount { get; set; }

    public long PaidByUserId { get; set; }

    public bool ExcludePayerFromShare { get; set; }

    public decimal SharePerPerson { get; set; }

    public long CreatedUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual TblUser CreatedUser { get; set; } = null!;

    public virtual TblExpenseList ExpenseList { get; set; } = null!;

    public virtual TblUser PaidByUser { get; set; } = null!;

    public virtual ICollection<TblShareRecord> TblShareRecords { get; set; } = new List<TblShareRecord>();
}
