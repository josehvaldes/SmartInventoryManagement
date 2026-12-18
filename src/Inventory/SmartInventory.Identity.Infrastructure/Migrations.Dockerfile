# EF Core migration bundle for AuthDbContext: the tables the Provisioning API uses.
# Runs once per deployment as the Container Apps job "caj-smartinventory-migrations-01" (docs/features/0004).
# The connection string comes from the ConnectionStrings__SmartInventoryDb environment variable.
#
# Build from the repository root:
#   docker build -f src/Inventory/SmartInventory.Identity.Infrastructure/Migrations.Dockerfile -t smartprovisioning-migrations .

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
# Same version as Microsoft.EntityFrameworkCore.Design in SmartInventory.Identity.Infrastructure.csproj
ARG EF_VERSION=10.0.5
RUN dotnet tool install --global dotnet-ef --version $EF_VERSION
ENV PATH="$PATH:/root/.dotnet/tools"
WORKDIR /repo
COPY src/Common/ src/Common/
COPY src/Inventory/SmartInventory.Domain/ src/Inventory/SmartInventory.Domain/
COPY src/Inventory/SmartInventory.Identity.Abstractions/ src/Inventory/SmartInventory.Identity.Abstractions/
COPY src/Inventory/SmartInventory.Identity.Infrastructure/ src/Inventory/SmartInventory.Identity.Infrastructure/
# The bundle step does not restore: restore for the target runtime first.
RUN dotnet restore src/Inventory/SmartInventory.Identity.Infrastructure --runtime linux-musl-x64
RUN dotnet ef migrations bundle \
      --project src/Inventory/SmartInventory.Identity.Infrastructure \
      --context AuthDbContext \
      --configuration Release \
      --target-runtime linux-musl-x64 --self-contained \
      --output /out/efbundle

# The bundle is self-contained: no .NET runtime needed, only its native dependencies.
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-alpine AS final
RUN apk add --no-cache icu-libs
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
USER $APP_UID
WORKDIR /app
COPY --from=build /out/efbundle .
# Applies the pending migrations and exits; running it again with nothing pending changes nothing.
ENTRYPOINT ["/bin/sh", "-c", "exec ./efbundle --connection \"$ConnectionStrings__SmartInventoryDb\""]
