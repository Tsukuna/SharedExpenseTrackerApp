namespace SharedExpenseTrackerApp.Database.DataStore;

public sealed class NotionOptions
{
    public const string SectionName = "Database:Notion";
    public const string DefaultApiVersion = "2022-06-28";

    public string ApiKey { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = DefaultApiVersion;
    public string UsersDatabaseId { get; set; } = string.Empty;
    public string GroupsDatabaseId { get; set; } = string.Empty;
    public string GroupMembersDatabaseId { get; set; } = string.Empty;
    public string ExpenseListsDatabaseId { get; set; } = string.Empty;
    public string SharedExpensesDatabaseId { get; set; } = string.Empty;
    public string ShareRecordsDatabaseId { get; set; } = string.Empty;

    public void Validate()
    {
        Require(ApiKey, nameof(ApiKey));
        Require(UsersDatabaseId, nameof(UsersDatabaseId));
        Require(GroupsDatabaseId, nameof(GroupsDatabaseId));
        Require(GroupMembersDatabaseId, nameof(GroupMembersDatabaseId));
        Require(ExpenseListsDatabaseId, nameof(ExpenseListsDatabaseId));
        Require(SharedExpensesDatabaseId, nameof(SharedExpensesDatabaseId));
        Require(ShareRecordsDatabaseId, nameof(ShareRecordsDatabaseId));
    }

    private static void Require(string value, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Configuration '{SectionName}:{propertyName}' is required when using the Notion provider.");
    }
}
