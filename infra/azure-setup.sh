#!/usr/bin/env bash
# One-off Azure setup for the live demo. Run it in Azure Cloud Shell (Bash): https://shell.azure.com
#
#   curl -fsSL https://raw.githubusercontent.com/AidaDaniyarova/student-early-alert/main/infra/azure-setup.sh -o azure-setup.sh
#   bash azure-setup.sh
#
# Creates, on free tiers:
#   - Azure SQL Database (serverless, free offer: 100,000 vCore seconds and 32 GB a month, pauses when used up)
#   - App Service plan F1 (Linux) and a .NET 10 web app with a system-assigned identity
#   - An Entra app registration that GitHub Actions uses to deploy with OIDC (no stored passwords)
# The SQL password and API key are generated here and go straight into App Service settings; they are never printed.
set -euo pipefail

REPO="${REPO:-AidaDaniyarova/student-early-alert}"
LOCATION="${LOCATION:-uksouth}"
RG="${RG:-rg-student-early-alert}"
SUFFIX="${SUFFIX:-$(openssl rand -hex 3)}"
APP="student-early-alert-$SUFFIX"
SQL_SERVER="sql-early-alert-$SUFFIX"
DB="EarlyAlert"
SQL_ADMIN="earlyalertadmin"
SQL_PASSWORD="$(openssl rand -base64 24 | tr -d '/+=')Aa1!"
API_KEY="$(openssl rand -hex 24)"

echo "==> Checking that App Service offers .NET 10 on Linux"
az webapp list-runtimes --os linux -o tsv | grep -q "DOTNETCORE:10.0" || { echo "DOTNETCORE:10.0 runtime not available"; exit 1; }

echo "==> Resource group $RG in $LOCATION"
az group create -n "$RG" -l "$LOCATION" -o none

echo "==> SQL server $SQL_SERVER and free database $DB"
az sql server create -g "$RG" -n "$SQL_SERVER" -l "$LOCATION" -u "$SQL_ADMIN" -p "$SQL_PASSWORD" --minimal-tls-version 1.2 -o none
az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n AllowAzureServices \
  --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none
az sql db create -g "$RG" -s "$SQL_SERVER" -n "$DB" \
  --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 \
  --use-free-limit --free-limit-exhaustion-behavior AutoPause -o none

echo "==> App Service plan (F1 Linux) and web app $APP"
az appservice plan create -g "$RG" -n "plan-$APP" --is-linux --sku F1 -l "$LOCATION" -o none
az webapp create -g "$RG" -p "plan-$APP" -n "$APP" --runtime "DOTNETCORE:10.0" -o none
az webapp update -g "$RG" -n "$APP" --https-only true -o none
az webapp config set -g "$RG" -n "$APP" --min-tls-version 1.2 --ftps-state Disabled --health-check-path /health -o none

CONN="Server=tcp:$SQL_SERVER.database.windows.net,1433;Database=$DB;User ID=$SQL_ADMIN;Password=$SQL_PASSWORD;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
az webapp config connection-string set -g "$RG" -n "$APP" -t SQLAzure --settings DefaultConnection="$CONN" -o none
az webapp config appsettings set -g "$RG" -n "$APP" -o none --settings \
  ASPNETCORE_ENVIRONMENT=Production \
  Database__MigrateOnStartup=true \
  Database__SeedDemoData=true \
  Integration__ApiKey="$API_KEY" \
  RiskAssessment__IntervalMinutes=360

echo "==> Deployment identity for GitHub Actions (OIDC)"
SUB_ID="$(az account show --query id -o tsv)"
TENANT_ID="$(az account show --query tenantId -o tsv)"
CLIENT_ID="$(az ad app create --display-name "github-$APP" --query appId -o tsv)"
az ad sp create --id "$CLIENT_ID" -o none
az ad app federated-credential create --id "$CLIENT_ID" -o none --parameters "{
  \"name\": \"github-production\",
  \"issuer\": \"https://token.actions.githubusercontent.com\",
  \"subject\": \"repo:$REPO:environment:production\",
  \"audiences\": [\"api://AzureADTokenExchange\"]
}"
APP_ID="$(az webapp show -g "$RG" -n "$APP" --query id -o tsv)"
# Retry: a new service principal can take a few seconds to become visible to role assignments.
for i in 1 2 3 4 5; do
  az role assignment create --assignee "$CLIENT_ID" --role "Website Contributor" --scope "$APP_ID" -o none && break
  sleep 10
done

cat <<OUT

Done. Copy everything between the lines back to Claude (none of it is secret):
----------------------------------------------------------------
AZURE_CLIENT_ID=$CLIENT_ID
AZURE_TENANT_ID=$TENANT_ID
AZURE_SUBSCRIPTION_ID=$SUB_ID
AZURE_WEBAPP_NAME=$APP
AZURE_RESOURCE_GROUP=$RG
URL=https://$APP.azurewebsites.net
----------------------------------------------------------------
To remove everything later: az group delete -n $RG --yes && az ad app delete --id $CLIENT_ID
The integration API key is in App Service > $APP > Environment variables > Integration__ApiKey.
OUT
