#See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:11.0-bookworm-slim-arm64v8 AS base
USER app
WORKDIR /app

# Angular client (RaceServer/ClientApp) => RaceServer/wwwroot
FROM --platform=$BUILDPLATFORM node:22-alpine AS client
WORKDIR /src/RaceServer/ClientApp
COPY ["RaceServer/ClientApp/package.json", "RaceServer/ClientApp/package-lock.json*", "./"]
RUN if [ -f package-lock.json ]; then npm ci --no-audit --no-fund; else npm install --no-audit --no-fund; fi
COPY ["RaceServer/ClientApp/", "./"]
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["RaceServer/RaceServer.csproj", "RaceServer/"]
COPY ["MqttService/MqttService.csproj", "MqttService/"]
RUN dotnet restore "./RaceServer/RaceServer.csproj"
COPY . .
COPY --from=client /src/RaceServer/wwwroot /src/RaceServer/wwwroot
WORKDIR "/src/RaceServer"
RUN dotnet build "./RaceServer.csproj" -c $BUILD_CONFIGURATION -o /app/build -p:SkipClientBuild=true

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./RaceServer.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false -r linux-arm64 -p:SkipClientBuild=true

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "RaceServer.dll"]
