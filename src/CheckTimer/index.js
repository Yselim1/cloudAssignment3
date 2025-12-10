const { DefaultAzureCredential } = require("@azure/identity");
const { AzureAppConfigurationClient } = require("@azure/app-configuration");
const { CosmosClient } = require("@azure/cosmos");
const axios = require("axios");
const { v4: uuidv4 } = require("uuid");

module.exports = async function (context, myTimer) {
    context.log('Timer trigger function running');

    // Get URLs from App Configuration
    const endpoint = process.env["APPCONFIG_ENDPOINT"];
    let urls = ["https://google.com"];
    if (endpoint) {
        try {
            const client = new AzureAppConfigurationClient(endpoint, new DefaultAzureCredential());
            const setting = await client.getConfigurationSetting({ key: "monitoredUrls" });
            if (setting && setting.value) {
                urls = setting.value.split(",").map(u => u.trim());
            }
        } catch (e) {
            context.log("AppConfig fetch failed, using default", e.message);
        }
    }

    // Connect to Cosmos DB
    const cosmosConn = process.env["COSMOS_CONNECTION_STRING"];
    let container;
    if (cosmosConn) {
        const client = new CosmosClient(cosmosConn);
        const { database } = await client.databases.createIfNotExists({ id: "monitoringdb" });
        const { container: c } = await database.containers.createIfNotExists({ id: "checks", partitionKey: { paths: ["/url"] } });
        container = c;
    }

    // Check URLs
    for (const url of urls) {
        const start = new Date();
        let status = "down", code = 0;
        try {
            const r = await axios.get(url, { timeout: 5000 });
            status = r.status === 200 ? "up" : "down";
            code = r.status;
        } catch {}
        const end = new Date();

        if (container) {
            await container.items.create({
                id: uuidv4(),
                url,
                status,
                statusCode: code,
                timestamp: end.toISOString()
            });
        }
        context.log(`Checked ${url}: ${status}`);
    }
};
