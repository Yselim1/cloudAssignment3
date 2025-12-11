using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

public class MonitorFunctions
{
    private readonly ILogger _logger;
    private readonly HttpClient _httpClient;
    private readonly Container _container;
    private readonly IConfiguration _configuration;

    public MonitorFunctions(ILoggerFactory loggerFactory, HttpClient httpClient, CosmosClient cosmosClient, IConfiguration configuration)
    {
        _logger = loggerFactory.CreateLogger<MonitorFunctions>();
        _httpClient = httpClient;
        _configuration = configuration;

        // Initialize Cosmos Container (Database: MonitorDB, Container: Results)
        // Ensure these names match what you create in Bicep
        _container = cosmosClient.GetContainer("MonitorDB", "Results");
    }

    // --- TIMER TRIGGER: Runs every X minutes ---
    // Schedule is read from App Settings (e.g., %ScheduleTriggerTime%)
    [Function("ScheduledHealthCheck")]
    public async Task RunTimer([TimerTrigger("%ScheduleTriggerTime%")] TimerInfo myTimer)
    {
        _logger.LogInformation($"Timer trigger executed at: {DateTime.Now}");

        // Read list of URLs from App Configuration (Expected format: "Url1;Url2;Url3" or JSON)
        string urlListString = _configuration["MonitoredUrls"]; 
        if (string.IsNullOrEmpty(urlListString))
        {
            _logger.LogWarning("No URLs found in configuration.");
            return;
        }

        var urls = urlListString.Split(';', StringSplitOptions.RemoveEmptyEntries);

        foreach (var url in urls)
        {
            await CheckAndSaveUrl(url.Trim());
        }
    }

    // --- HTTP TRIGGER: Manual Check or Query ---
    [Function("ManualCheck")]
    public async Task<HttpResponseData> RunHttp([HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequestData req)
    {
        _logger.LogInformation("HTTP trigger processed a request.");

        // Check if user wants to force a check for a specific URL
        string? manualUrl = req.Query["url"];

        if (!string.IsNullOrEmpty(manualUrl))
        {
            var result = await CheckAndSaveUrl(manualUrl);
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(result);
            return response;
        }
        else
        {
            // If no URL provided, return the last 10 records from Cosmos
            var query = new QueryDefinition("SELECT TOP 10 * FROM c ORDER BY c.Timestamp DESC");
            var iterator = _container.GetItemQueryIterator<UrlStatus>(query);
            var results = new List<UrlStatus>();

            while (iterator.HasMoreResults)
            {
                var response = await iterator.ReadNextAsync();
                results.AddRange(response);
            }

            var httpResponse = req.CreateResponse(HttpStatusCode.OK);
            await httpResponse.WriteAsJsonAsync(results);
            return httpResponse;
        }
    }

    // Helper method to check URL and save to Cosmos
    private async Task<UrlStatus> CheckAndSaveUrl(string url)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var status = new UrlStatus { Url = url, Timestamp = DateTime.UtcNow };

        try
        {
            var response = await _httpClient.GetAsync(url);
            stopwatch.Stop();

            status.StatusCode = (int)response.StatusCode;
            status.ResponseTimeMs = stopwatch.ElapsedMilliseconds;
            status.Status = response.IsSuccessStatusCode ? "Up" : "Down";
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.StatusCode = 0;
            status.ResponseTimeMs = stopwatch.ElapsedMilliseconds;
            status.Status = "Down";
            _logger.LogError($"Error checking {url}: {ex.Message}");
        }

        // Save to Cosmos DB
        await _container.CreateItemAsync(status, new PartitionKey(status.id));
        return status;
    }
}