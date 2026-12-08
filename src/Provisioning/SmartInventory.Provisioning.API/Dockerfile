# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS base
RUN apk add --no-cache icu-libs
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /
COPY ["src/Provisioning/SmartInventory.Provisioning.API/SmartInventory.Provisioning.API.csproj", "src/Provisioning/SmartInventory.Provisioning.API/"]
COPY ["src/Common/SmartInventory.Common/SmartInventory.Common.csproj", "src/Common/SmartInventory.Common/"]
COPY ["src/Inventory/SmartInventory.Domain/SmartInventory.Domain.csproj", "src/Inventory/SmartInventory.Domain/"]
COPY ["src/Inventory/SmartInventory.Identity.Abstractions/SmartInventory.Identity.Abstractions.csproj", "src/Inventory/SmartInventory.Identity.Abstractions/"]
COPY ["src/Inventory/SmartInventory.Identity.Infrastructure/SmartInventory.Identity.Infrastructure.csproj", "src/Inventory/SmartInventory.Identity.Infrastructure/"]
COPY ["src/Provisioning/SmartInventory.Provisioning.Application/SmartInventory.Provisioning.Application.csproj", "src/Provisioning/SmartInventory.Provisioning.Application/"]
COPY ["src/Provisioning/SmartInventory.Provisioning.Contracts/SmartInventory.Provisioning.Contracts.csproj", "src/Provisioning/SmartInventory.Provisioning.Contracts/"]
COPY ["src/Provisioning/SmartInventory.Provisioning.Infrastructure/SmartInventory.Provisioning.Infrastructure.csproj", "src/Provisioning/SmartInventory.Provisioning.Infrastructure/"]
COPY ["src/Provisioning/SmartInventory.Provisioning.Observability/SmartInventory.Provisioning.Observability.csproj", "src/Provisioning/SmartInventory.Provisioning.Observability/"]
COPY ["src/Provisioning/SmartInventory.Provisioning.Jobs/SmartInventory.Provisioning.Jobs.csproj", "src/Provisioning/SmartInventory.Provisioning.Jobs/"]
RUN dotnet restore "./src/Provisioning/SmartInventory.Provisioning.API/SmartInventory.Provisioning.API.csproj"
COPY . .
WORKDIR "/src/Provisioning/SmartInventory.Provisioning.API"
RUN dotnet build "./SmartInventory.Provisioning.API.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./SmartInventory.Provisioning.API.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SmartInventory.Provisioning.API.dll"]