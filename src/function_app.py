import azure.functions as func
import datetime
import requests
import os
import logging
import json
import uuid  # <--- ADDED THIS
from azure.identity import DefaultAzureCredential
from azure.keyvault.secrets import SecretClient
from azure.appconfiguration import AzureAppConfigurationClient
from azure.cosmos import CosmosClient, PartitionKey

app = func.FunctionApp()

def get_cosmos_container():
    keyvault_url = os.getenv("KEYVAULT_URL")

    # Local dev fallback
    if not keyvault_url:
        return None

    try:
        credential = DefaultAzureCredential()
        secret_client = SecretClient(vault_url=keyvault_url, credential=credential)

        secret = secret_client.get_secret("CosmosConnectionString")
        if not secret or not secret.value:
            return None

        client = CosmosClient.from_connection_string(secret.value)
        db = client.create_database_if_not_exists(id="monitoringdb")

        container = db.create_container_if_not_exists(
            id="checks",
            partition_key=PartitionKey(path="/url")
        )
        return db.get_container_client("checks")

    except Exception as e:
        logging.error(f"Cosmos init failed: {str(e)}")
        return None

def get_urls_from_app_config():
    endpoint = os.getenv("APPCONFIG_ENDPOINT")

    if not endpoint:
        return ["https://google.com"]

    credential = DefaultAzureCredential()
    client = AzureAppConfigurationClient(base_url=endpoint, credential=credential)

    try:
        setting = client.get_configuration_setting(key="monitoredUrls")
        if not setting or not setting.value:
            return ["https://google.com"]
    except:
        return ["https://google.com"]

    return [u.strip() for u in setting.value.split(",")]

# Timer Trigger
@app.timer_trigger(schedule="0 */5 * * * *", arg_name="mytimer")
def timer_check(mytimer: func.TimerRequest) -> None:
    urls = get_urls_from_app_config()
    container = get_cosmos_container()

    if not container:
        logging.error("Cosmos container not available — skipping execution")
        return

    for url in urls:
        start = datetime.datetime.utcnow()

        try:
            r = requests.get(url, timeout=5)
            status = "up" if r.status_code == 200 else "down"
            code = r.status_code
        except:
            status = "down"
            code = 0

        end = datetime.datetime.utcnow()

        # UPDATED HERE: Use uuid for ID
        container.create_item({
            "id": str(uuid.uuid4()),
            "url": url,
            "status": status,
            "statusCode": code,
            "timestamp": end.isoformat()
        })

@app.function_name(name="HttpCheck")
@app.route(route="check")
def http_check(req: func.HttpRequest) -> func.HttpResponse:
    url = req.params.get("url")

    if not url:
        return func.HttpResponse("Missing url parameter", status_code=400)

    container = get_cosmos_container()
    start = datetime.datetime.utcnow()

    try:
        r = requests.get(url, timeout=5)
        status = "up" if r.status_code == 200 else "down"
        code = r.status_code
    except:
        status = "down"
        code = 0

    end = datetime.datetime.utcnow()

    result = {
        "url": url,
        "status": status,
        "statusCode": code,
        "timestamp": end.isoformat()
    }

    # Only write to Cosmos if available
    if container:
        # UPDATED HERE: Use uuid for ID
        container.create_item({
            "id": str(uuid.uuid4()),
            **result
        })

    return func.HttpResponse(json.dumps(result), mimetype="application/json")