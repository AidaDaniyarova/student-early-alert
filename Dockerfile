# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore needs the full source: the SDK only adds Blazor's framework assets
# (blazor.web.js) when it can see the .razor components at restore time.
COPY StudentEarlyAlert.slnx global.json ./
COPY src/ src/
RUN dotnet restore src/EarlyAlert.Web/EarlyAlert.Web.csproj
RUN dotnet publish src/EarlyAlert.Web/EarlyAlert.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "EarlyAlert.Web.dll"]
