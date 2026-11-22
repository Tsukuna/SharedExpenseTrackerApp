using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace SharedExpenseTrackerApp.Database.AppDbContextModels;

public partial class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<TblExpenseList> TblExpenseLists { get; set; }

    public virtual DbSet<TblGroup> TblGroups { get; set; }

    public virtual DbSet<TblGroupMember> TblGroupMembers { get; set; }

    public virtual DbSet<TblShareRecord> TblShareRecords { get; set; }

    public virtual DbSet<TblSharedExpense> TblSharedExpenses { get; set; }

    public virtual DbSet<TblUser> TblUsers { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TblExpenseList>(entity =>
        {
            entity.ToTable("TblExpenseList");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedUserId).HasColumnName("created_user_id");
            entity.Property(e => e.GroupId).HasColumnName("group_id");
            entity.Property(e => e.IsDefault).HasColumnName("is_default");
            entity.Property(e => e.Name).HasColumnName("name");

            entity.HasOne(d => d.CreatedUser).WithMany(p => p.TblExpenseLists)
                .HasForeignKey(d => d.CreatedUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblExpenseList_created_user");

            entity.HasOne(d => d.Group).WithMany(p => p.TblExpenseLists)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK_TblExpenseList_group");
        });

        modelBuilder.Entity<TblGroup>(entity =>
        {
            entity.ToTable("TblGroup");

            entity.HasIndex(e => e.ShareCode, "UQ_TblGroup_share_code").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedUserId).HasColumnName("created_user_id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.ShareCode)
                .HasMaxLength(20)
                .HasColumnName("share_code");

            entity.HasOne(d => d.CreatedUser).WithMany(p => p.TblGroups)
                .HasForeignKey(d => d.CreatedUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblGroup_created_user");
        });

        modelBuilder.Entity<TblGroupMember>(entity =>
        {
            entity.ToTable("TblGroupMember");

            entity.HasIndex(e => new { e.GroupId, e.UserId }, "UQ_TblGroupMember_group_user").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .HasColumnName("description");
            entity.Property(e => e.GroupId).HasColumnName("group_id");
            entity.Property(e => e.JoinedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("joined_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.Group).WithMany(p => p.TblGroupMembers)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK_TblGroupMember_group");

            entity.HasOne(d => d.User).WithMany(p => p.TblGroupMembers)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK_TblGroupMember_user");
        });

        modelBuilder.Entity<TblShareRecord>(entity =>
        {
            entity.ToTable("TblShareRecord");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Amount)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("amount");
            entity.Property(e => e.ConfirmedByUserId).HasColumnName("confirmed_by_user_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.IsPaidFirst).HasColumnName("is_paid_first");
            entity.Property(e => e.SettledAt)
                .HasPrecision(0)
                .HasColumnName("settled_at");
            entity.Property(e => e.SharedExpenseId).HasColumnName("shared_expense_id");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("REMAINING")
                .HasColumnName("status");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.ConfirmedByUser).WithMany(p => p.TblShareRecordConfirmedByUsers)
                .HasForeignKey(d => d.ConfirmedByUserId)
                .HasConstraintName("FK_TblShareRecord_confirmed_by");

            entity.HasOne(d => d.SharedExpense).WithMany(p => p.TblShareRecords)
                .HasForeignKey(d => d.SharedExpenseId)
                .HasConstraintName("FK_TblShareRecord_shared_expense");

            entity.HasOne(d => d.User).WithMany(p => p.TblShareRecordUsers)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblShareRecord_user");
        });

        modelBuilder.Entity<TblSharedExpense>(entity =>
        {
            entity.ToTable("TblSharedExpense");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Amount)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("amount");
            entity.Property(e => e.Category)
                .HasMaxLength(100)
                .HasColumnName("category");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedUserId).HasColumnName("created_user_id");
            entity.Property(e => e.Description)
                .HasMaxLength(500)
                .HasColumnName("description");
            entity.Property(e => e.ExcludePayerFromShare).HasColumnName("exclude_payer_from_share");
            entity.Property(e => e.ExpenseListId).HasColumnName("expense_list_id");
            entity.Property(e => e.Name)
                .HasMaxLength(500)
                .HasColumnName("name");
            entity.Property(e => e.PaidByUserId).HasColumnName("paid_by_user_id");
            entity.Property(e => e.SharePerPerson)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("share_per_person");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasColumnName("updated_at");

            entity.HasOne(d => d.CreatedUser).WithMany(p => p.TblSharedExpenseCreatedUsers)
                .HasForeignKey(d => d.CreatedUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblSharedExpense_created_user");

            entity.HasOne(d => d.ExpenseList).WithMany(p => p.TblSharedExpenses)
                .HasForeignKey(d => d.ExpenseListId)
                .HasConstraintName("FK_TblSharedExpense_expense_list");

            entity.HasOne(d => d.PaidByUser).WithMany(p => p.TblSharedExpensePaidByUsers)
                .HasForeignKey(d => d.PaidByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblSharedExpense_paid_by_user");
        });

        modelBuilder.Entity<TblUser>(entity =>
        {
            entity.ToTable("TblUser");

            entity.HasIndex(e => e.PhoneNumber, "UQ_TblUser_phone_number").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.FullName).HasColumnName("full_name");
            entity.Property(e => e.Password)
                .HasMaxLength(255)
                .HasColumnName("password");
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("phone_number");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
