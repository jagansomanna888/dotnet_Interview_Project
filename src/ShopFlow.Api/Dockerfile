# =====================================================================================
#  ShopFlow.Api Dockerfile – multi-stage build (Handbook §19.5)
#  Build context = REPOSITORY ROOT:   docker build -f src/ShopFlow.Api/Dockerfile -t shopflow-api .
#  Why multi-stage? The SDK image (~800 MB, compilers) is needed to BUILD, but not to RUN.
#  The final image only contains the small ASP.NET runtime (~220 MB) + our published files,
#  so it starts faster, ships less attack surface and costs less to store and pull.
# =====================================================================================

# ---------- Stage 1: base runtime image (what the app runs on) ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
# .NET 8+ images listen on port 8080 (not 80) so a NON-ROOT user may bind it (ports below 1024 need root).
EXPOSE 8080

# ---------- Stage 2: build (full SDK) ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy ONLY the files that influence "dotnet restore" first.
# Docker caches each layer. As long as these files do not change, the slow restore layer is reused
# and editing a .cs file does not re-download all NuGet packages.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ShopFlow.Domain/ShopFlow.Domain.csproj src/ShopFlow.Domain/
COPY src/ShopFlow.Application/ShopFlow.Application.csproj src/ShopFlow.Application/
COPY src/ShopFlow.Infrastructure/ShopFlow.Infrastructure.csproj src/ShopFlow.Infrastructure/
COPY src/ShopFlow.Api/ShopFlow.Api.csproj src/ShopFlow.Api/
RUN dotnet restore src/ShopFlow.Api/ShopFlow.Api.csproj

# Now copy all source code. Only this layer and the ones after it are rebuilt on a code change.
COPY src/ src/

# ---------- Stage 3: publish (compile + produce the deployable output) ----------
FROM build AS publish
# --no-restore: packages are already restored above. UseAppHost=false: no native executable needed, we run 'dotnet'.
RUN dotnet publish src/ShopFlow.Api/ShopFlow.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Stage 4: final image ----------
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# $APP_UID is defined by Microsoft's images (user "app", id 1654). Running as non-root limits the damage
# if an attacker breaks into the app (Handbook §13.5, §19.5).
USER $APP_UID

ENV ASPNETCORE_HTTP_PORTS=8080
ENTRYPOINT ["dotnet", "ShopFlow.Api.dll"]
