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
LOCATION="${LOCATION:-swedencentral}"  # uksouth refused new SQL servers on a student subscription
RG="${RG:-rg-student-early-alert}"
# The suffix is remembered so a re-run after a failure continues with the same resources.
SUFFIX_FILE="$HOME/.student-early-alert-suffix"
SUFFIX="${SUFFIX:-$(cat "$SUFFIX_FILE" 2>/dev/null || openssl rand -hex 3)}"
echo "$SUFFIX" > "$SUFFIX_FILE"
APP="student-early-alert-$SUFFIX"
SQL_SERVER="sql-early-alert-$SUFFIX"
DB="EarlyAlert"
SQL_ADMIN="earlyalertadmin"
SQL_PASSWORD="$(openssl rand -base64 24 | tr -d '/+=')Aa1!"
API_KEY="$(openssl rand -hex 24)"

echo "==> Choosing the .NET runtime for App Service on Linux"
# The CLI prints runtimes as e.g. "DOTNETCORE:10.0" or "DOTNETCORE|10.0" depending on its version.
RUNTIMES="$(az webapp list-runtimes --os linux -o json 2>/dev/null || true)"
if echo "$RUNTIMES" | grep -qiE 'DOTNETCORE[:|]10\.0'; then
  RUNTIME="DOTNETCORE:10.0"
else
  echo "    .NET 10 is not listed by this CLI version; available .NET runtimes:"
  echo "$RUNTIMES" | grep -ioE 'DOTNETCORE[:|][0-9.]+' | sort -u | sed 's/^/      /'
  RUNTIME="${RUNTIME:-DOTNETCORE:10.0}"
  echo "    Trying $RUNTIME anyway (override with RUNTIME=...)."
fi

echo "==> Registering resource providers (needed once on a new subscription, takes a minute or two)"
for ns in Microsoft.Web Microsoft.Sql; do
  az provider register --namespace "$ns" --wait -o none
done

echo "==> Resource group $RG in $LOCATION"
az group create -n "$RG" -l "$LOCATION" -o none

echo "==> SQL server $SQL_SERVER and free database $DB"
if az sql server show -g "$RG" -n "$SQL_SERVER" -o none 2>/dev/null; then
  echo "    exists, resetting its admin password so the app gets a known one"
  az sql server update -g "$RG" -n "$SQL_SERVER" -p "$SQL_PASSWORD" -o none
else
  az sql server create -g "$RG" -n "$SQL_SERVER" -l "$LOCATION" -u "$SQL_ADMIN" -p "$SQL_PASSWORD" --minimal-tls-version 1.2 -o none
fi
# A new server can take a little while to become visible to other commands.
for i in $(seq 1 30); do az sql server show -g "$RG" -n "$SQL_SERVER" -o none 2>/dev/null && break; sleep 10; done
retry() { for i in 1 2 3 4 5 6; do "$@" && return 0; echo "    retrying in 15 s..."; sleep 15; done; return 1; }
retry az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n AllowAzureServices \
  --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none
if ! az sql db show -g "$RG" -s "$SQL_SERVER" -n "$DB" -o none 2>/dev/null; then
  retry az sql db create -g "$RG" -s "$SQL_SERVER" -n "$DB" \
    --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 \
    --use-free-limit --free-limit-exhaustion-behavior AutoPause -o none
fi

echo "==> App Service plan (F1 Linux) and web app $APP"
az appservice plan create -g "$RG" -n "plan-$APP" --is-linux --sku F1 -l "$LOCATION" -o none
az webapp show -g "$RG" -n "$APP" -o none 2>/dev/null || \
  az webapp create -g "$RG" -p "plan-$APP" -n "$APP" --runtime "$RUNTIME" -o none
az webapp update -g "$RG" -n "$APP" --https-only true -o none
az webapp config set -g "$RG" -n "$APP" --min-tls-version 1.2 --ftps-state Disabled -o none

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
CLIENT_ID="$(az ad app list --display-name "github-$APP" --query "[0].appId" -o tsv 2>/dev/null || true)"
if [ -n "$CLIENT_ID" ] || { CLIENT_ID="$(az ad app create --display-name "github-$APP" --query appId -o tsv 2>/tmp/ad-error.txt)" && [ -n "$CLIENT_ID" ]; }; then
  az ad sp show --id "$CLIENT_ID" -o none 2>/dev/null || az ad sp create --id "$CLIENT_ID" -o none
  # GitHub now puts immutable IDs in the OIDC subject (repo:owner@<owner-id>/name@<repo-id>:...).
  # Register both that form and the classic name-only form, so either token format is accepted.
  REPO_IDS="$(curl -fsSL "https://api.github.com/repos/$REPO" | python3 -c 'import json,sys; r=json.load(sys.stdin); print(r["owner"]["id"], r["id"])' || true)"
  SUBJECTS="github-production=repo:$REPO:environment:production"
  if [ -n "$REPO_IDS" ]; then
    read -r OWNER_ID REPO_ID <<<"$REPO_IDS"
    SUBJECTS="$SUBJECTS github-production-ids=repo:${REPO%%/*}@$OWNER_ID/${REPO##*/}@$REPO_ID:environment:production"
  fi
  for pair in $SUBJECTS; do
    NAME="${pair%%=*}"; SUBJECT="${pair#*=}"
    az ad app federated-credential list --id "$CLIENT_ID" --query "[?name=='$NAME']" -o tsv | grep -q . || \
    az ad app federated-credential create --id "$CLIENT_ID" -o none --parameters "{
      \"name\": \"$NAME\",
      \"issuer\": \"https://token.actions.githubusercontent.com\",
      \"subject\": \"$SUBJECT\",
      \"audiences\": [\"api://AzureADTokenExchange\"]
    }"
  done
  APP_ID="$(az webapp show -g "$RG" -n "$APP" --query id -o tsv)"
  # Retry: a new service principal can take a few seconds to become visible to role assignments.
  for i in 1 2 3 4 5; do
    az role assignment create --assignee "$CLIENT_ID" --role "Website Contributor" --scope "$APP_ID" -o none && break
    sleep 10
  done
else
  # Some university tenants do not let students register applications. Fall back to a publish profile,
  # which the person stores as a GitHub secret themselves.
  echo "    Could not create an app registration ($(head -c 200 /tmp/ad-error.txt))."
  echo "    Falling back to a publish profile."
  CLIENT_ID=""
  az resource update -g "$RG" --namespace Microsoft.Web --resource-type basicPublishingCredentialsPolicies \
    --parent "sites/$APP" -n scm --set properties.allow=true -o none
  az webapp deployment list-publishing-profiles -g "$RG" -n "$APP" --xml > publish-profile.xml
fi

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
To remove everything later: az group delete -n $RG --yes ${CLIENT_ID:+&& az ad app delete --id $CLIENT_ID}
The integration API key is in App Service > $APP > Environment variables > Integration__ApiKey.
OUT

if [ -z "$CLIENT_ID" ]; then
  cat <<OUT2
ONE MORE STEP (publish profile fallback): run  cat publish-profile.xml  and copy ALL of it into a new
GitHub secret named AZURE_WEBAPP_PUBLISH_PROFILE:
https://github.com/$REPO/settings/secrets/actions/new
This one IS secret: paste it only into GitHub, not into chat. Then delete the file: rm publish-profile.xml
OUT2
fi
