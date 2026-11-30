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
WORKDIR /src
COPY ["SmartInventory.Provisioning.API.csproj","."]
COPY ["SmartInventory.Provisioning.Application/SmartInventory.Provisioning.Application.csproj", "SmartInventory.Provisioning.Application/"]
COPY ["SmartInventory.Provisioning.Infrastructure/SmartInventory.Provisioning.Infrastructure.csproj", "SmartInventory.Provisioning.Infrastructure/"]
COPY ["SmartInventory.Provisioning.Contracts/SmartInventory.Provisioning.Contracts.csproj", "SmartInventory.Provisioning.Contracts/"]
COPY ["SmartInventory.Provisioning.Observability/SmartInventory.Provisioning.Observability.csproj", "SmartInventory.Provisioning.Observability/"]
COPY ["../../Inventory/SmartInventory.Domain/SmartInventory.Domain.csproj", "SmartInventory.Domain/"]
COPY ["../../Inventory/SmartInventory.Identity.Abstractions/SmartInventory.Identity.Abstractions.csproj", "SmartInventory.Identity.Abstractions/"]
COPY ["../../Inventory/SmartInventory.Identity/SmartInventory.Identity.csproj", "SmartInventory.Identity/"]

RUN dotnet restore "./SmartInventory.Provisioning.API.csproj"
COPY . .
WORKDIR "/src/."
RUN dotnet build "./SmartInventory.Provisioning.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./SmartInventory.Provisioning.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SmartInventory.Provisioning.API.dll"]