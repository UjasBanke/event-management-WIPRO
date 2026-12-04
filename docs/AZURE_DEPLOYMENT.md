# Azure deployment (free tier)

Target: **one Azure App Service (F1 Free, Linux, .NET 8)** hosting the API + SPA, deployed by GitHub Actions.
Replace the placeholders in `<angle brackets>`. Commands use the Azure CLI (`az login` first) – or do the same clicks in the portal.

## 1. Create the resources

```bash
RG=rg-xyzevents; LOC=centralindia; PLAN=plan-xyzevents; APP=<unique-app-name>
az group create -n $RG -l $LOC
az appservice plan create -g $RG -n $PLAN --sku F1 --is-linux
az webapp create -g $RG -p $PLAN -n $APP --runtime "DOTNETCORE:8.0"
```

## 2. Choose a database

**Option A – SQLite on the App Service disk (simplest, free):** good for a demo. Data lives under `/home` and survives restarts.
```bash
az webapp config appsettings set -g $RG -n $APP --settings \
  Database__Provider=Sqlite "ConnectionStrings__Default=Data Source=/home/eventmanagement.db"
```

**Option B – Azure SQL Database (free offer):** in the portal create *SQL Database → Apply free offer*, allow Azure services in the server firewall, then:
```bash
az webapp config appsettings set -g $RG -n $APP --settings \
  Database__Provider=SqlServer \
  "ConnectionStrings__Default=Server=tcp:<server>.database.windows.net,1433;Database=<db>;User ID=<user>;Password=<password>;Encrypt=True;"
```
For SQL Server, generate migrations once and commit them (applied automatically on startup, see `DbInitializer`):
```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate -p src/EventManagement.Infrastructure -s src/EventManagement.Api -o Persistence/Migrations
```
> The migration must be created for the SQL Server provider, so temporarily set `Database__Provider=SqlServer` in your shell when running the command.
> Better still, store the connection string as a **Key Vault reference** (`@Microsoft.KeyVault(SecretUri=…)`) and use Managed Identity.

## 3. Application settings (secrets – never in git)

```bash
az webapp config appsettings set -g $RG -n $APP --settings \
  "Jwt__Key=$(openssl rand -base64 48)" \
  Seed__AdminEmail=admin@xyzevents.com "Seed__AdminPassword=<strong-password>" \
  Auth__ExposeResetToken=false Swagger__Enabled=false
```
Portal → *Monitoring → Health check* → path `/health`. Optionally add an **Application Insights** resource and set `APPLICATIONINSIGHTS_CONNECTION_STRING`; logs: *Monitoring → Log stream*.

## 4. Connect GitHub Actions

1. Portal → your App Service → *Settings → Configuration → General settings* → turn **SCM Basic Auth Publishing Credentials = On**.
2. *Overview → Get publish profile* (downloads a `.PublishSettings` file).
3. GitHub repo → *Settings → Secrets and variables → Actions*:
   * **Secret** `AZURE_WEBAPP_PUBLISH_PROFILE` = the whole file contents
   * **Variable** `AZURE_WEBAPP_NAME` = `<unique-app-name>`
4. *Settings → Environments → production* → add yourself as required reviewer (environment protection – good to demonstrate).
5. Push/merge to `main` → **Deploy to Azure** runs → open `https://<app>.azurewebsites.net`.

## 5. Verify & collect evidence for submission

* `https://<app>.azurewebsites.net/health` → `{"status":"Healthy"}`
* Sign in as the seeded admin, create an Organiser, publish an event, book as a Participant.
* Take screenshots: resource group, App Service overview, App Settings (values hidden), Actions run (green), the live site.

## Notes

* **F1 limits:** 60 CPU-min/day, no deployment slots, app sleeps when idle (first request is slow). For a staging slot use the **B1/S1** plan, or create a second free app (`<app>-staging`) and a second workflow targeting it.
* Alternative deploy paths (document the one you use): Zip deploy `az webapp deploy --src-path publish.zip --type zip`, or the included `Dockerfile` with Azure Container Apps.
* Delete everything when done: `az group delete -n $RG`.
