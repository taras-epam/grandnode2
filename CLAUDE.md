# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
# Install required workload
dotnet workload install aspire

# Restore & build
dotnet restore GrandNode.sln
dotnet build GrandNode.sln --configuration Release

# Run the web app (requires MongoDB running)
dotnet run --project src/Web/Grand.Web

# Run all tests
dotnet test GrandNode.sln

# Run a specific test project
dotnet test ./src/Tests/Grand.Business.Catalog.Tests/Grand.Business.Catalog.Tests.csproj

# MongoDB via Docker (required for tests and local dev)
docker run -d -p 127.0.0.1:27017:27017 --name mongodb mongo
```

## Architecture

**GrandNode 2** is an open-source e-commerce platform on .NET 10 + MongoDB with multi-store, multi-vendor, multi-tenant, and multi-language support. Version: 2.4.0.

### Layer Structure

```
src/Core/       → Domain entities, data access (MongoDB), infrastructure, plugin/module system
src/Business/   → Business logic per domain (Catalog, Checkout, Customers, Marketing, CMS, etc.)
src/Web/        → ASP.NET Core web apps: Grand.Web (entry point), Grand.Web.Admin, Grand.Web.Store, Grand.Web.Vendor
src/Modules/    → Optional features: API, Installer, Migration, ScheduledTasks
src/Plugins/    → Third-party integrations: payments, shipping, auth, taxes, widgets
src/Tests/      → MSTest unit tests mirroring Business/* and Core/* projects
src/Aspire/     → .NET Aspire cloud-native hosting
```

### Key Patterns

**CQRS via MediatR:** All business operations go through `IMediator`. Commands and queries live in `Commands/` and `Queries/` subfolders inside each Business project. Event handlers are in `Events/Handlers/`.

**Repository pattern:** `IRepository<T>` (MongoDB-backed) is the only data access abstraction. Entities inherit `BaseEntity`. Use `UpdateBuilder<T>.Create().Set(...)` for type-safe partial updates.

**Plugin system:** Plugins are DLLs under `src/Plugins/`, shadow-copied to `Plugins/bin/` at runtime. `PluginManager` loads them dynamically. Installed plugins tracked in `App_Data/installed-plugins.txt`.

**Module system:** Optional modules (e.g., API, ScheduledTasks) enabled via `FeatureManagement` config section. `ModuleLoader` loads them without rebuild.

**DI registration:** `StartupBase` in `Grand.Infrastructure` orchestrates all service registrations. `Scrutor` is used for assembly scanning. AutoMapper profiles implement `IAutoMapperProfile`. FluentValidation validators implement `IValidatorConsumer<T>`.

**Context interfaces:** `IWorkContext` and `IStoreContext` provide current customer/store context throughout the request pipeline.

**Configuration:** Main config in `src/Web/Grand.Web/App_Data/appsettings.json`. Central NuGet versions in `Directory.Packages.props`. Shared build props in `src/Build/Grand.Common.props`.

### Test Structure

Tests use MSTest + Moq. Test classes have `[TestClass]` attribute with `[TestInitialize]` setup methods. MongoDB integration tests use `MongoDBRepositoryTest<T>`. Each Business project has a corresponding test project under `src/Tests/`.