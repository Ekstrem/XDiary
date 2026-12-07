FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# DO-125 / BE-163: РєРѕРЅС‚РµРєСЃС‚ СЃР±РѕСЂРєРё вЂ” РљРћР Р•РќР¬ РіСЂСѓРїРїС‹ (`6-msa`), РєР°Рє Сѓ BC-*: СЃ BE-163 ApiGateway СЃСЃС‹Р»Р°РµС‚СЃСЏ РЅР°
# ..\Shared\XDiary.Contracts (GET /version, /metrics), РєРѕС‚РѕСЂРѕРіРѕ РІ РєРѕРЅС‚РµРєСЃС‚Рµ РїР°РїРєРё РЅРµС‚ вЂ” Release 46735768325:
# CS0246 'XDiary' not found. РЎ СЂР°СЃС€РёСЂРµРЅРёРµРј РєРѕРЅС‚РµРєСЃС‚Р° РґРѕ `6-msa` (tools/release_build.py, b3ec3aaed) РїСѓС‚Рё РІ COPY
# СЃС‚Р°Р»Рё РєРѕСЂРЅРµРІС‹РјРё. Р’РѕСЃСЃС‚Р°РЅРѕРІР»РµРЅРёРµ вЂ” СЃР»РѕСЏРјРё СЂР°РґРё РєСЌС€Р°: С‚РѕР»СЊРєРѕ С‚Рѕ, С‡С‚Рѕ РЅСѓР¶РЅРѕ restore, РїРѕС‚РѕРј РІРµСЃСЊ РєРѕРЅС‚РµРєСЃС‚.
COPY Directory.Build.props ./
COPY ApiGateway/nuget.config ApiGateway/
COPY ApiGateway/ApiGateway.csproj ApiGateway/
COPY Shared/XDiary.Contracts/XDiary.Contracts.csproj Shared/XDiary.Contracts/
# ADR-035 (BE-163): sha of the commit for GET /version (AssemblyInformationalVersion "1.0.0+<sha>");
# the build context has no .git, so release.yml must pass --build-arg SOURCE_REVISION_ID=<sha> (DO).
ARG SOURCE_REVISION_ID=""
RUN dotnet restore ApiGateway/ApiGateway.csproj

COPY . .
RUN dotnet publish ApiGateway/ApiGateway.csproj -c Release -o /app/publish --no-restore -p:SourceRevisionId=$SOURCE_REVISION_ID

FROM base AS final
# ADR-035 (BE-163): OCI revision label (same ARG as the build stage).
ARG SOURCE_REVISION_ID=""
LABEL org.opencontainers.image.revision=$SOURCE_REVISION_ID
ARG DEPLOYMENT_PROFILE=Single
ENV ASPNETCORE_ENVIRONMENT=${DEPLOYMENT_PROFILE}
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ApiGateway.dll"]
