# Imagen de la API de FleetFlow (multi-stage).
# Uso: docker build -t fleetflow-api .

# Etapa 1: build de producción del frontend Angular.
FROM node:22-alpine AS web
WORKDIR /web
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# Etapa 2: build de la API.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo los ficheros de proyecto, para cachear el restore.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/BuildingBlocks/FleetFlow.SharedKernel/*.csproj src/BuildingBlocks/FleetFlow.SharedKernel/
COPY src/FleetFlow.ServiceDefaults/*.csproj src/FleetFlow.ServiceDefaults/
COPY src/FleetFlow.Api/*.csproj src/FleetFlow.Api/
COPY src/Modules/ src/Modules/
RUN dotnet restore src/FleetFlow.Api/FleetFlow.Api.csproj

COPY src/ src/
RUN dotnet publish src/FleetFlow.Api/FleetFlow.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
# El frontend se sirve desde wwwroot (spec 010).
COPY --from=web /web/dist/frontend/browser ./wwwroot
USER $APP_UID
ENTRYPOINT ["dotnet", "FleetFlow.Api.dll"]
