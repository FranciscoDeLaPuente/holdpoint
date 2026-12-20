# Contexto de construcción: la raíz del repositorio (las consultas están en db/queries/bff/).
FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /repo
COPY Directory.Build.props global.json ./
COPY db/queries/bff db/queries/bff
COPY src/Holdpoint.Domain src/Holdpoint.Domain
COPY src/Holdpoint.Bff src/Holdpoint.Bff
RUN dotnet publish src/Holdpoint.Bff/Holdpoint.Bff.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Holdpoint.Bff.dll"]
