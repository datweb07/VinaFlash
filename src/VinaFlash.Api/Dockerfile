# ============================================================
# Stage 1: Build & Publish (.NET 10 SDK Alpine)
# ============================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Copy riêng các file .csproj trước để tận dụng Docker layer cache khi restore NuGet
COPY src/VinaFlash.Domain/VinaFlash.Domain.csproj src/VinaFlash.Domain/
COPY src/VinaFlash.Application/VinaFlash.Application.csproj src/VinaFlash.Application/
COPY src/VinaFlash.Infrastructure.Server/VinaFlash.Infrastructure.Server.csproj src/VinaFlash.Infrastructure.Server/
COPY src/VinaFlash.Api/VinaFlash.Api.csproj src/VinaFlash.Api/

RUN dotnet restore src/VinaFlash.Api/VinaFlash.Api.csproj

# Copy source code và publish bản Release
COPY src/VinaFlash.Domain/ src/VinaFlash.Domain/
COPY src/VinaFlash.Application/ src/VinaFlash.Application/
COPY src/VinaFlash.Infrastructure.Server/ src/VinaFlash.Infrastructure.Server/
COPY src/VinaFlash.Api/ src/VinaFlash.Api/

RUN dotnet publish src/VinaFlash.Api/VinaFlash.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# ============================================================
# Stage 2: Runtime (.NET 10 ASP.NET Core Alpine - nhẹ & an toàn)
# ============================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# curl: để Docker healthcheck gọi /health
# krb5-libs: Npgsql nạp thư viện này khi mở kết nối, thiếu thì mỗi lần khởi động log báo lỗi
# icu-*, tzdata: Alpine không có sẵn ngôn ngữ và múi giờ. Thiếu thì định dạng tiền Việt văng lỗi,
# chuỗi ngày không theo giờ của người học, bộ lọc tên bỏ sót chữ có dấu
RUN apk add --no-cache curl krb5-libs icu-libs icu-data-full tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

# Chạy dưới quyền non-root chuẩn bảo mật của .NET 10 container image
USER $APP_UID

ENTRYPOINT ["dotnet", "VinaFlash.Api.dll"]
