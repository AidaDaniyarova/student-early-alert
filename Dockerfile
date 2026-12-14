# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the dependency layer is cached between code changes.
COPY StudentEarlyAlert.slnx ./
COPY src/EarlyAlert.Domain/EarlyAlert.Domain.csproj src/EarlyAlert.Domain/
COPY src/EarlyAlert.Application/EarlyAlert.Application.csproj src/EarlyAlert.Application/
COPY src/EarlyAlert.Infrastructure/EarlyAlert.Infrastructure.csproj src/EarlyAlert.Infrastructure/
COPY src/EarlyAlert.Web/EarlyAlert.Web.csproj src/EarlyAlert.Web/
RUN dotnet restore src/EarlyAlert.Web/EarlyAlert.Web.csproj

COPY src/ src/
RUN dotnet publish src/EarlyAlert.Web/EarlyAlert.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "EarlyAlert.Web.dll"]
