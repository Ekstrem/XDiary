FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
# ADR-035 (BE-163): sha of the commit for GET /version (AssemblyInformationalVersion "1.0.0+<sha>");
# the build context has no .git, so release.yml must pass --build-arg SOURCE_REVISION_ID=<sha> (DO).
ARG SOURCE_REVISION_ID=""
RUN dotnet restore BC-AppleHealthGateway/src/AppleHealthGateway.Api/AppleHealthGateway.Api.csproj
RUN dotnet publish BC-AppleHealthGateway/src/AppleHealthGateway.Api/AppleHealthGateway.Api.csproj -c Release -o /app/publish --no-restore -p:SourceRevisionId=$SOURCE_REVISION_ID
FROM base AS final
# ADR-035 (BE-163): OCI revision label (same ARG as the build stage).
ARG SOURCE_REVISION_ID=""
LABEL org.opencontainers.image.revision=$SOURCE_REVISION_ID
ARG DEPLOYMENT_PROFILE=Single
ENV ASPNETCORE_ENVIRONMENT=${DEPLOYMENT_PROFILE}
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AppleHealthGateway.Api.dll"]