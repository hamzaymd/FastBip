
# FastBip: React frontend + ASP.NET Core API in one container.
# Build from the repository root.

# ── Frontend ────────────────────────────────────────────────────────────────
FROM node:24-alpine AS frontend
WORKDIR /src

COPY FastFront/FastBipFront/package.json FastFront/FastBipFront/package-lock.json ./
RUN npm ci

COPY FastFront/FastBipFront/ ./

ARG VITE_API_BASE_URL=
ARG VITE_DEMO_MODE=true

ENV VITE_API_BASE_URL=${VITE_API_BASE_URL} \
    VITE_DEMO_MODE=${VITE_DEMO_MODE}

RUN npm run build

# ── API ─────────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src

COPY FastBip/FastBip.csproj ./
RUN dotnet restore ./FastBip.csproj

COPY FastBip/ ./
RUN dotnet publish ./FastBip.csproj -c Release -o /out /p:UseAppHost=false

# ── Runtime ─────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Required native GSSAPI/Kerberos runtime library.
RUN sed -i 's|http://archive.ubuntu.com/ubuntu/|https://mirrors.edge.kernel.org/ubuntu/|g; s|http://security.ubuntu.com/ubuntu/|https://mirrors.edge.kernel.org/ubuntu/|g' /etc/apt/sources.list.d/ubuntu.sources \
    && apt-get -o Acquire::Retries=2 -o Acquire::https::Timeout=30 update \
    && apt-get -o Acquire::Retries=2 -o Acquire::https::Timeout=30 install -y --no-install-recommends libgssapi-krb5-2 curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=api /out ./
COPY --from=frontend /src/dist ./wwwroot

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    Demo__Enabled=false \
    Database__Provider=Sqlite \
    ConnectionStrings__DefaultConnection="Data Source=/data/fastbip.db" \
    Frontend__BaseUrl=http://localhost:8080

# Persistent storage for SQLite demo data and ASP.NET Core Data Protection.
RUN mkdir -p /data /home/app/.aspnet/DataProtection-Keys \
    && chown -R $APP_UID:$APP_UID /data /home/app/.aspnet

USER $APP_UID

VOLUME ["/data"]

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "FastBip.dll"]
