# syntax=docker/dockerfile:1
# Image of the MedicalRecords API. Build context: repository root (ProjectReference to Healthy.Shared and Directory.* files).
#   docker build -f Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api/Dockerfile .
# Base images are pinned by digest (D6); Dependabot (ecosystem docker) keeps them up to date.

FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:8e275ae10c1e25bad09a33afd15ae38a96fb8c7b7183b3a158a35d58e4dd46da AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY Healthy.Shared/src Healthy.Shared/src
COPY Healthy.MedicalRecords/src Healthy.MedicalRecords/src
RUN dotnet restore Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api/Healthy.MedicalRecords.Api.csproj
RUN dotnet publish Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api/Healthy.MedicalRecords.Api.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:70aed2775011f119f2f2cca25a498b252db7bd67e6a683fd2b76ac729c21e784 AS final
# The aspnet image has neither curl nor wget: curl is needed by the HEALTHCHECK (D26).
RUN apt-get update \
    && apt-get install --no-install-recommends -y curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=5s --start-period=30s --retries=5 \
    CMD curl --fail --silent http://localhost:8080/health/live || exit 1
ARG VERSION=dev
ARG REVISION=unknown
LABEL org.opencontainers.image.title="healthy-medicalrecords-api" \
      org.opencontainers.image.source="https://github.com/Shaykh/Healthy" \
      org.opencontainers.image.revision="${REVISION}" \
      org.opencontainers.image.version="${VERSION}"
ENTRYPOINT ["dotnet", "Healthy.MedicalRecords.Api.dll"]
