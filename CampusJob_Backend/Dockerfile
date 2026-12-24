FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/CampusJob.Domain/CampusJob.Domain.csproj src/CampusJob.Domain/
COPY src/CampusJob.Application/CampusJob.Application.csproj src/CampusJob.Application/
COPY src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj src/CampusJob.Infrastructure/
COPY src/CampusJob.API/CampusJob.API.csproj src/CampusJob.API/

RUN dotnet restore src/CampusJob.API/CampusJob.API.csproj

COPY src/ src/
RUN dotnet publish src/CampusJob.API/CampusJob.API.csproj -c Release -o /app/publish /p:UseAppHost=false

# --- Cập nhật database (docker compose production chạy một lần mỗi lần deploy) ---
FROM build AS migrations-build
RUN dotnet tool install dotnet-ef --version 8.0.11 --tool-path /tools
RUN /tools/dotnet-ef migrations bundle \
    --project src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj \
    --startup-project src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj \
    --configuration Release \
    --output /out/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:8.0-jammy AS migrator
WORKDIR /migrator
RUN apt-get update \
    && apt-get install -y --no-install-recommends mysql-client \
    && rm -rf /var/lib/apt/lists/*
COPY --from=migrations-build /out/efbundle ./efbundle
COPY docs/database/seed_m2_admin_and_campuses.sql ./seed/10_admin_areas.sql
COPY docs/database/seed_ai_moderation_policies.sql ./seed/20_moderation_policies.sql
COPY docs/database/seed_reference_catalog.sql ./seed/90_reference_catalog.sql
COPY docker-migrate.sh ./docker-migrate.sh
RUN sed -i 's/\r$//' docker-migrate.sh && chmod +x docker-migrate.sh efbundle
ENTRYPOINT ["/migrator/docker-migrate.sh"]

# --- API (phải là stage cuối vì docker-compose.yml local build không chỉ định target) ---
FROM mcr.microsoft.com/dotnet/aspnet:8.0-jammy AS final
WORKDIR /app
EXPOSE 8080
EXPOSE 8081
ENV ASPNETCORE_URLS=http://+:8080

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl mysql-client \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
COPY docker-entrypoint.sh /app/docker-entrypoint.sh
RUN sed -i 's/\r$//' /app/docker-entrypoint.sh && chmod +x /app/docker-entrypoint.sh

ENTRYPOINT ["/app/docker-entrypoint.sh"]
