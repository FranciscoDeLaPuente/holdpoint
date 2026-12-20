# Contexto de construcción: la raíz del repositorio (las migraciones están en db/migrations/).
FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /repo
COPY Directory.Build.props global.json ./
COPY db/migrations db/migrations
COPY src/Holdpoint.Data.Migrations src/Holdpoint.Data.Migrations
RUN dotnet publish src/Holdpoint.Data.Migrations/Holdpoint.Data.Migrations.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/runtime:10.0.15
WORKDIR /app
COPY --from=build /out .
ENTRYPOINT ["dotnet", "Holdpoint.Data.Migrations.dll"]
