# VinaFlash - Offline-First Flashcard App & .NET Backend API

[![.NET](https://img.shields.io/badge/.NET-8.0%20LTS%20%2F%20MAUI%2010-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![SQLite](https://img.shields.io/badge/SQLite-Offline%20Local-003B57?logo=sqlite&logoColor=white)](https://www.sqlite.org/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)](https://www.docker.com/)
[![Tests](https://img.shields.io/badge/xUnit%20Tests-27%20Passed-10B981)](#chạy-kiểm-thử-unit--integration-tests)

**VinaFlash** là ứng dụng học từ vựng tiếng Anh bằng flashcard theo thuật toán lặp lại ngắt quãng **SM-2 (Spaced Repetition)**, xây dựng theo **Clean Architecture** với lõi nghiệp vụ dùng chung giữa **Mobile App (.NET MAUI, Offline-First SQLite)** và **Backend REST API (ASP.NET Core, EF Core, PostgreSQL)**.

## Giao diện Mobile

<p align="center">
  <img src="Screenshot_1797906613.png" width="200" alt="Mobile screen 1" />
  <img src="Screenshot_1797906795.png" width="200" alt="Mobile screen 2" />
  <img src="Screenshot_1797906816.png" width="200" alt="Mobile screen 3" />
  <img src="Screenshot_1797906832.png" width="200" alt="Mobile screen 4" />
</p>

## Giao diện Admin

![alt text](image.png)
![alt text](image-1.png)

## Cách thiết lập ở local

### 1. Chạy Kiểm thử (249 Unit + Integration + Security Tests)
```powershell
dotnet test tests/VinaFlash.Tests/VinaFlash.Tests.csproj --verbosity minimal
```

### 2. Chạy Backend API
```powershell
dotnet run --project src/VinaFlash.Api
```

### 3. Build Mobile App (Windows & Android)
```powershell
dotnet build src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -f net10.0-windows10.0.19041.0

dotnet build src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -f net10.0-android -p:AndroidSdkDirectory=D:\Sdk
```

### 4. Chạy Web Admin 2.0
```powershell
npm --prefix web/admin run typecheck
npm --prefix web/admin run dev
```