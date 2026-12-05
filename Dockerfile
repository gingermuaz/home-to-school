# syntax=docker/dockerfile:1

# One image holds both the API and the web app it serves.

# 1. Build the web app. Its output lands in src/HomeToSchool.Api/wwwroot (see web/vite.config.ts).
FROM node:25-alpine AS web
WORKDIR /repo/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# 2. Restore, then publish the API. Project files are copied first so the
#    restore layer is reused until a dependency changes.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /repo
COPY Directory.Build.props ./
COPY src/HomeToSchool.Core/HomeToSchool.Core.csproj src/HomeToSchool.Core/
COPY src/HomeToSchool.Optimisation/HomeToSchool.Optimisation.csproj src/HomeToSchool.Optimisation/
COPY src/HomeToSchool.Persistence/HomeToSchool.Persistence.csproj src/HomeToSchool.Persistence/
COPY src/HomeToSchool.Api/HomeToSchool.Api.csproj src/HomeToSchool.Api/
RUN dotnet restore src/HomeToSchool.Api/HomeToSchool.Api.csproj
COPY src/ src/
COPY --from=web /repo/src/HomeToSchool.Api/wwwroot src/HomeToSchool.Api/wwwroot
RUN dotnet publish src/HomeToSchool.Api/HomeToSchool.Api.csproj --configuration Release --no-restore --output /app

# 3. Runtime only: no SDK, no Node, and not running as root.
#    The default (glibc) image is used on purpose: OR-Tools ships a native library that needs it.
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "HomeToSchool.Api.dll"]
