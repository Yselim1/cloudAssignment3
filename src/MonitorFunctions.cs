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

    public MonitorFunctions(ILoggerFactory loggerFactory, IHttpClientFactory httpClientFactory, CosmosClient cosmosClient, IConfiguration configuration)
    {
        _logger = loggerFactory.CreateLogger<MonitorFunctions>();
        
        _httpClient = httpClientFactory.CreateClient(); 
        
        _configuration = configuration;
        _container = cosmosClient.GetContainer("monitoringdb", "urlstatus");
    }

    // --- TIMER TRIGGER: Runs every X minutes ---
    // Schedule is read from App Settings (e.g., %ScheduleTriggerTime%)
    [Function("ScheduledHealthCheck")]
    public async Task RunTimer([TimerTrigger("%ScheduleTriggerTime%")] TimerInfo myTimer)
    {
        _logger.LogInformation($"Timer trigger executed at: {DateTime.Now}");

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
    public async Task<HttpResponseData> RunHttp([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequestData req)
    {
        _logger.LogInformation("HTTP trigger processed a request. ");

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
            // CHANGE: Use dynamic instead of UrlStatus to read data
            var iterator = _container.GetItemQueryIterator<dynamic>(query); 
            var results = new List<dynamic>();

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
    private async Task<object> CheckAndSaveUrl(string url)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        int code = 0;
        string statusText = "Down";

        try
        {
            // Ensure URL has http/https prefix for GetAsync
            string targetUrl = url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : $"https://{url}";
            
            var response = await _httpClient.GetAsync(targetUrl);
            stopwatch.Stop();

            code = (int)response.StatusCode;
            statusText = response.IsSuccessStatusCode ? "Up" : "Down";
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError($"Error checking {url}: {ex.Message}");
        }
        
        // 1. Define the object to save (using an anonymous type)
        var record = new 
        {
            id = Guid.NewGuid().ToString(),
            url = url,
            Status = statusText,
            StatusCode = code,
            ResponseTimeMs = stopwatch.ElapsedMilliseconds,
            Timestamp = DateTime.UtcNow
        };


        // 2. Save to Cosmos DB
        // FIX: The partition key MUST use the /url field, not the id field.
        await _container.CreateItemAsync(record, new PartitionKey(record.url));
        
        return record;
    }
}