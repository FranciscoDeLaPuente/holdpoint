# Contexto de construcción: la raíz del repositorio (las consultas están en db/queries/gateway/).
FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /repo
COPY Directory.Build.props global.json ./
COPY db/queries/gateway db/queries/gateway
COPY src/Holdpoint.Domain src/Holdpoint.Domain
COPY src/Holdpoint.Gateway src/Holdpoint.Gateway
RUN dotnet publish src/Holdpoint.Gateway/Holdpoint.Gateway.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=build /out .
# :8080 lo publica el compose solo en 127.0.0.1; :8090 es interno.
EXPOSE 8080 8090
ENTRYPOINT ["dotnet", "Holdpoint.Gateway.dll"]
