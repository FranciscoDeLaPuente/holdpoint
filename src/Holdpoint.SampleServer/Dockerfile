# Contexto de construcción: la raíz del repositorio.
FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /repo
COPY Directory.Build.props global.json ./
COPY src/Holdpoint.SampleServer src/Holdpoint.SampleServer
RUN dotnet publish src/Holdpoint.SampleServer/Holdpoint.SampleServer.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Holdpoint.SampleServer.dll"]
