const { DefaultAzureCredential } = require("@azure/identity");
const { CosmosClient } = require("@azure/cosmos");
const axios = require("axios");
const { v4: uuidv4 } = require("uuid");

module.exports = async function (context, req) {
    const url = req.query.url;
    if (!url) {
        context.res = { status: 400, body: "Missing url parameter" };
        return;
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

    const start = new Date();
    let status = "down", code = 0;
    try {
        const r = await axios.get(url, { timeout: 5000 });
        status = r.status === 200 ? "up" : "down";
        code = r.status;
    } catch {}
    const end = new Date();

    const result = { url, status, statusCode: code, timestamp: end.toISOString() };

    if (container) {
        await container.items.create({ id: uuidv4(), ...result });
    }

    context.res = { status: 200, body: result };
};
