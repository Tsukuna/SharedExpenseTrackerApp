namespace SharedExpenseTrackerApp.Domain.Shared
{
    /// <summary>
    /// String constants for the Status column in TblShareRecord.
    /// Kept as strings to stay compatible with the database column type.
    /// </summary>
    public static class ShareRecordStatus
    {
        /// <summary>The payer's own share — already covered when they paid upfront.</summary>
        public const string Paid = "Paid";

        /// <summary>A participant who still owes their share.</summary>
        public const string Remaining = "Remaining";

        /// <summary>A participant who has settled (paid back) their share.</summary>
        public const string Settled = "Settled";
    }
}
