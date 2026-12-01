FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# DO-125 / BE-163: контекст сборки — КОРЕНЬ группы (`6-msa`), как у BC-*: с BE-163 ApiGateway ссылается на
# ..\Shared\XDiary.Contracts (GET /version, /metrics), которого в контексте папки нет — Release 46735768325:
# CS0246 'XDiary' not found. С расширением контекста до `6-msa` (tools/release_build.py, b3ec3aaed) пути в COPY
# стали корневыми. Восстановление — слоями ради кэша: только то, что нужно restore, потом весь контекст.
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
