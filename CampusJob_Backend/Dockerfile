FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/CampusJob.Domain/CampusJob.Domain.csproj src/CampusJob.Domain/
COPY src/CampusJob.Application/CampusJob.Application.csproj src/CampusJob.Application/
COPY src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj src/CampusJob.Infrastructure/
COPY src/CampusJob.API/CampusJob.API.csproj src/CampusJob.API/

RUN dotnet restore src/CampusJob.API/CampusJob.API.csproj

COPY src/ src/
RUN dotnet publish src/CampusJob.API/CampusJob.API.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0-jammy AS final
WORKDIR /app
EXPOSE 8080
EXPOSE 8081
ENV ASPNETCORE_URLS=http://+:8080

RUN apt-get update \
    && apt-get install -y --no-install-recommends mysql-client \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
COPY docker-entrypoint.sh /app/docker-entrypoint.sh
RUN sed -i 's/\r$//' /app/docker-entrypoint.sh && chmod +x /app/docker-entrypoint.sh

ENTRYPOINT ["/app/docker-entrypoint.sh"]
