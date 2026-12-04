FROM node:24-alpine AS web
WORKDIR /web
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/ForeverSky.Domain/ForeverSky.Domain.csproj ForeverSky.Domain/
COPY backend/ForeverSky.Data/ForeverSky.Data.csproj ForeverSky.Data/
COPY backend/ForeverSky.Business/ForeverSky.Business.csproj ForeverSky.Business/
COPY backend/ForeverSky.Api/ForeverSky.Api.csproj ForeverSky.Api/
RUN dotnet restore ForeverSky.Api/ForeverSky.Api.csproj
COPY backend/ForeverSky.Domain/ ForeverSky.Domain/
COPY backend/ForeverSky.Data/ ForeverSky.Data/
COPY backend/ForeverSky.Business/ ForeverSky.Business/
COPY backend/ForeverSky.Api/ ForeverSky.Api/
RUN dotnet publish ForeverSky.Api/ForeverSky.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
COPY --from=web /web/dist ./wwwroot
ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet ForeverSky.Api.dll"]
