# Demo image for FastBip: one container, one port, no external database.
#
#   docker build -t fastbip-demo .
#   docker run -d --name fastbip-demo -p 8080:8080 -v fastbip-demo-data:/data \
#     -e Frontend__BaseUrl=https://demo.example.com fastbip-demo
#
# Build from the repository root so both projects are in the build context.

# ── Frontend ────────────────────────────────────────────────────────────────
FROM node:24-alpine AS frontend
WORKDIR /src

COPY FastFront/FastBipFront/package.json FastFront/FastBipFront/package-lock.json ./
RUN npm ci

COPY FastFront/FastBipFront/ ./

# Empty base URL: the SPA calls /api on its own origin, where this image serves
# it. The demo flag makes the sign-in page show the seeded credentials.
ENV VITE_API_BASE_URL= \
    VITE_DEMO_MODE=true
RUN npm run build

# ── API ─────────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src

COPY FastBip/FastBip.csproj ./
RUN dotnet restore ./FastBip.csproj

COPY FastBip/ ./
# Name the project: the folder also holds FastBip.slnx, which references the test
# project that is deliberately not part of the image.
RUN dotnet publish ./FastBip.csproj -c Release -o /out /p:UseAppHost=false

# ── Runtime ─────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=api /out ./
COPY --from=frontend /src/dist ./wwwroot

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    Demo__Enabled=true \
    Database__Provider=Sqlite \
    ConnectionStrings__DefaultConnection="Data Source=/data/fastbip.db" \
    Frontend__BaseUrl=http://localhost:8080

# The SQLite file lives in a volume so the demo survives a container restart.
RUN mkdir -p /data && chown -R $APP_UID /data

USER $APP_UID
VOLUME ["/data"]
EXPOSE 8080

ENTRYPOINT ["dotnet", "FastBip.dll"]
