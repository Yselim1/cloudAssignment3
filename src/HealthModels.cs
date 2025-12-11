using System;

public class UrlStatus
{
    public string id { get; set; } = Guid.NewGuid().ToString(); // Cosmos DB requires an 'id'
    public string Url { get; set; }
    public int StatusCode { get; set; }
    public string Status { get; set; } // "Up" or "Down"
    public long ResponseTimeMs { get; set; }
    public DateTime Timestamp { get; set; }
}