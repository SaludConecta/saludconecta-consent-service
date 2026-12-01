# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY Directory.Build.props Directory.Packages.props ./
COPY src/SaludConecta.Consent.Domain/SaludConecta.Consent.Domain.csproj src/SaludConecta.Consent.Domain/
COPY src/SaludConecta.Consent.Application/SaludConecta.Consent.Application.csproj src/SaludConecta.Consent.Application/
COPY src/SaludConecta.Consent.Infrastructure/SaludConecta.Consent.Infrastructure.csproj src/SaludConecta.Consent.Infrastructure/
COPY src/SaludConecta.Consent.Interfaces/SaludConecta.Consent.Interfaces.csproj src/SaludConecta.Consent.Interfaces/
RUN dotnet restore src/SaludConecta.Consent.Interfaces/SaludConecta.Consent.Interfaces.csproj

COPY src/ src/
RUN dotnet publish src/SaludConecta.Consent.Interfaces/SaludConecta.Consent.Interfaces.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
RUN mkdir -p /app/keys && chown -R $APP_UID /app/keys
USER $APP_UID
ENTRYPOINT ["dotnet", "SaludConecta.Consent.Interfaces.dll"]
