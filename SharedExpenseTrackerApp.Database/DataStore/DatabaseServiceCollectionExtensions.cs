using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedExpenseTrackerApp.Database.AppDbContextModels;

namespace SharedExpenseTrackerApp.Database.DataStore;

public static class DatabaseServiceCollectionExtensions
{
    public const string ProviderConfigKey = "Database:Provider";
    public const string NotionProvider = "Notion";
    public const string SqlServerProvider = "SqlServer";

    public static IServiceCollection AddAppDataStore(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration[ProviderConfigKey]?.Trim();
        if (string.IsNullOrEmpty(provider))
            provider = SqlServerProvider;

        if (provider.Equals(NotionProvider, StringComparison.OrdinalIgnoreCase))
        {
            var notionOptions = new NotionOptions();
            configuration.GetSection(NotionOptions.SectionName).Bind(notionOptions);
            notionOptions.Validate();

            services.AddSingleton(notionOptions);
            services.AddSingleton<NotionClient>();
            services.AddScoped<IAppDataStore, NotionAppDataStore>();
            return services;
        }

        if (provider.Equals(SqlServerProvider, StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is required when using the SqlServer provider.");

            services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
            services.AddScoped<IAppDataStore, SqlAppDataStore>();
            return services;
        }

        throw new InvalidOperationException(
            $"Unsupported '{ProviderConfigKey}' value '{provider}'. Expected '{NotionProvider}' or '{SqlServerProvider}'.");
    }
}
