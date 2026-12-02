# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project files and restore dependencies first for better layer caching
COPY ["InventoryManagementSystem.API/InventoryManagementSystem.API.csproj", "InventoryManagementSystem.API/"]
COPY ["InventoryManagementSystem.Business/InventoryManagementSystem.Business.csproj", "InventoryManagementSystem.Business/"]
COPY ["InventoryManagementSystem.DataAccess/InventoryManagementSystem.DataAccess.csproj", "InventoryManagementSystem.DataAccess/"]
RUN dotnet restore "InventoryManagementSystem.API/InventoryManagementSystem.API.csproj"

# Copy source and publish Release build
COPY ["InventoryManagementSystem.API/", "InventoryManagementSystem.API/"]
COPY ["InventoryManagementSystem.Business/", "InventoryManagementSystem.Business/"]
COPY ["InventoryManagementSystem.DataAccess/", "InventoryManagementSystem.DataAccess/"]
RUN dotnet publish "InventoryManagementSystem.API/InventoryManagementSystem.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build /app/publish .

# Run as built-in non-root user provided by .NET 8 ASP.NET image
USER $APP_UID

ENTRYPOINT ["dotnet", "InventoryManagementSystem.API.dll"]
