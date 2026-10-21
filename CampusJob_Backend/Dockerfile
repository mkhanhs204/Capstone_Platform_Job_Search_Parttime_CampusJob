FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081
ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/CampusJob.Domain/CampusJob.Domain.csproj", "src/CampusJob.Domain/"]
COPY ["src/CampusJob.Application/CampusJob.Application.csproj", "src/CampusJob.Application/"]
COPY ["src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj", "src/CampusJob.Infrastructure/"]
COPY ["src/CampusJob.API/CampusJob.API.csproj", "src/CampusJob.API/"]

RUN dotnet restore "src/CampusJob.API/CampusJob.API.csproj"
COPY . .
WORKDIR "/src/src/CampusJob.API"
RUN dotnet build "CampusJob.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "CampusJob.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "CampusJob.API.dll"]
