namespace SharedExpenseTrackerApp.Domain.Shared;

/// <summary>
/// String constants for the Status column in TblShareRecord.
/// Kept as strings to stay compatible with the database column type.
/// </summary>
public static class ShareRecordStatus
{
    public const string Paid = "Paid";
    public const string Remaining = "Remaining";
    public const string Settled = "Settled";

    public static bool IsRemaining(string? status) =>
        string.Equals(status, Remaining, StringComparison.OrdinalIgnoreCase);

    public static bool IsSettled(string? status) =>
        string.Equals(status, Settled, StringComparison.OrdinalIgnoreCase);
}
