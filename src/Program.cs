using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureAppConfiguration(config =>
    {
        // Connect to Azure App Configuration
        // The connection string comes from the Environment Variable "AppConfigConnectionString"
        var settings = config.Build();
        var appConfigConn = settings["AppConfigConnectionString"];
        
        if (!string.IsNullOrEmpty(appConfigConn))
        {
            config.AddAzureAppConfiguration(appConfigConn);
        }
    })
    .ConfigureServices((context, services) =>
    {
        // Register HttpClient for checking URLs
        services.AddHttpClient();

        // Register Cosmos DB Client as a Singleton
        services.AddSingleton<CosmosClient>(s =>
        {
            var connString = context.Configuration["CosmosDbConnectionString"];
            return new CosmosClient(connString);
        });
    })
    .Build();

host.Run();