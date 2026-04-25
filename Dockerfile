FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/OrderProcessing.Api/OrderProcessing.Api.csproj",             "src/OrderProcessing.Api/"]
COPY ["src/OrderProcessing.Application/OrderProcessing.Application.csproj", "src/OrderProcessing.Application/"]
COPY ["src/OrderProcessing.Domain/OrderProcessing.Domain.csproj",       "src/OrderProcessing.Domain/"]
COPY ["src/OrderProcessing.Infrastructure/OrderProcessing.Infrastructure.csproj", "src/OrderProcessing.Infrastructure/"]

RUN dotnet restore "src/OrderProcessing.Api/OrderProcessing.Api.csproj"

COPY . .

RUN dotnet publish "src/OrderProcessing.Api/OrderProcessing.Api.csproj" \
    -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "OrderProcessing.Api.dll"]
