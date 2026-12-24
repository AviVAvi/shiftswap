# 1. Build the Vue app
FROM node:24-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

# 2. Build the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /app
COPY global.json Directory.Build.props ./
COPY src/ShiftSwap.Domain/*.csproj src/ShiftSwap.Domain/
COPY src/ShiftSwap.Infrastructure/*.csproj src/ShiftSwap.Infrastructure/
COPY src/ShiftSwap.Api/*.csproj src/ShiftSwap.Api/
RUN dotnet restore src/ShiftSwap.Api
COPY src/ src/
RUN dotnet publish src/ShiftSwap.Api -c Release -o /out --no-restore

# 3. One small image that serves both
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /out ./
COPY --from=web /web/dist ./wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ShiftSwap.Api.dll"]
