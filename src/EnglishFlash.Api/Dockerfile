# ============================================================
# Stage 1: Build & Publish (.NET 8 SDK Alpine)
# ============================================================
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

# Copy riêng các file .csproj trước để tận dụng Docker layer cache khi restore NuGet
COPY src/EnglishFlash.Domain/EnglishFlash.Domain.csproj src/EnglishFlash.Domain/
COPY src/EnglishFlash.Application/EnglishFlash.Application.csproj src/EnglishFlash.Application/
COPY src/EnglishFlash.Infrastructure.Server/EnglishFlash.Infrastructure.Server.csproj src/EnglishFlash.Infrastructure.Server/
COPY src/EnglishFlash.Api/EnglishFlash.Api.csproj src/EnglishFlash.Api/

RUN dotnet restore src/EnglishFlash.Api/EnglishFlash.Api.csproj

# Copy source code và publish bản Release
COPY src/EnglishFlash.Domain/ src/EnglishFlash.Domain/
COPY src/EnglishFlash.Application/ src/EnglishFlash.Application/
COPY src/EnglishFlash.Infrastructure.Server/ src/EnglishFlash.Infrastructure.Server/
COPY src/EnglishFlash.Api/ src/EnglishFlash.Api/

RUN dotnet publish src/EnglishFlash.Api/EnglishFlash.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# ============================================================
# Stage 2: Runtime (.NET 8 ASP.NET Core Alpine - nhẹ & an toàn)
# ============================================================
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS runtime
WORKDIR /app

# Cài curl để Docker healthcheck gọi /health
RUN apk add --no-cache curl

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

# Chạy dưới quyền non-root chuẩn bảo mật của .NET 8 container image
USER $APP_UID

ENTRYPOINT ["dotnet", "EnglishFlash.Api.dll"]
