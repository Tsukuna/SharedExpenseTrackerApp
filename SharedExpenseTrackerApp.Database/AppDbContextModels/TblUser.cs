using System;
using System.Collections.Generic;

namespace SharedExpenseTrackerApp.Database.AppDbContextModels;

public partial class TblUser
{
    public long Id { get; set; }

    public string FullName { get; set; } = null!;

    public string PhoneNumber { get; set; } = null!;

    public string Password { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<TblExpenseList> TblExpenseLists { get; set; } = new List<TblExpenseList>();

    public virtual ICollection<TblGroupMember> TblGroupMembers { get; set; } = new List<TblGroupMember>();

    public virtual ICollection<TblGroup> TblGroups { get; set; } = new List<TblGroup>();

    public virtual ICollection<TblShareRecord> TblShareRecordConfirmedByUsers { get; set; } = new List<TblShareRecord>();

    public virtual ICollection<TblShareRecord> TblShareRecordUsers { get; set; } = new List<TblShareRecord>();

    public virtual ICollection<TblSharedExpense> TblSharedExpenseCreatedUsers { get; set; } = new List<TblSharedExpense>();

    public virtual ICollection<TblSharedExpense> TblSharedExpensePaidByUsers { get; set; } = new List<TblSharedExpense>();
}
