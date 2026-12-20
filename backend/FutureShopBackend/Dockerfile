# Контекст збірки — папка backend/ (бо API посилається на сусідні проєкти).
# Збірка: docker compose -f dev/docker-compose.yml up -d --build
# Образ міграцій: docker build --target migrations -f FutureShopBackend/Dockerfile -t marketplace-migrations .

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
# Спершу лише .csproj, щоб restore кешувався між збірками
COPY FutureShopBackend/FutureShopBackend.Api.csproj FutureShopBackend/
COPY FutureShopBackend.Application/FutureShopBackend.Application.csproj FutureShopBackend.Application/
COPY FutureShopBackend.Domain/FutureShopBackend.Domain.csproj FutureShopBackend.Domain/
COPY FutureShopBackend.Infrastructure/FutureShopBackend.Infrastructure.csproj FutureShopBackend.Infrastructure/
RUN dotnet restore FutureShopBackend/FutureShopBackend.Api.csproj
COPY . .
RUN dotnet publish FutureShopBackend/FutureShopBackend.Api.csproj -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

# Пакет міграцій (EF bundle): один файл, якому не потрібен .NET
FROM build AS migrations-build
WORKDIR /src/FutureShopBackend
RUN dotnet tool restore \
    && dotnet ef migrations bundle \
        --project ../FutureShopBackend.Infrastructure/FutureShopBackend.Infrastructure.csproj \
        --startup-project FutureShopBackend.Api.csproj \
        --self-contained -r linux-x64 -o /out/efbundle

# Образ міграцій для сервера: запускається перед новою версією backend, рядок підключення — в --connection
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0.15 AS migrations
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
COPY --from=migrations-build /out/efbundle /app/efbundle
USER $APP_UID
ENTRYPOINT ["/app/efbundle"]

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "FutureShopBackend.Api.dll"]
