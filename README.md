# VinaFlash - Offline-First Flashcard App & .NET Backend API

[![.NET](https://img.shields.io/badge/.NET-10%20LTS%20%2F%20MAUI%2010-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![SQLite](https://img.shields.io/badge/SQLite-Offline%20Local-003B57?logo=sqlite&logoColor=white)](https://www.sqlite.org/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)](https://www.docker.com/)
[![Tests](https://img.shields.io/badge/xUnit%20Tests-27%20Passed-10B981)](#chạy-kiểm-thử-unit--integration-tests)

**VinaFlash** is an English-learning app for Vietnamese speakers. It combines a guided lesson path (listening, speaking, translation, and sentence building) with vocabulary flashcards scheduled by the **SM-2 spaced repetition** algorithm. Built on **Clean Architecture**, it shares one core of business logic between the **.NET MAUI app** (Android and Windows, offline-first with SQLite) and the **REST API** (ASP.NET Core, EF Core, PostgreSQL), with a **Next.js** admin dashboard.

## Giao diện Mobile

<p align="center">
  <img src="1.jpg" width="200" alt="Mobile screen 1" />
  <img src="2.jpg" width="200" alt="Mobile screen 2" />
  <img src="3.jpg" width="200" alt="Mobile screen 3" />
  <img src="4.jpg" width="200" alt="Mobile screen 4" />
</p>

## Giao diện Admin

![alt text](image.png)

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