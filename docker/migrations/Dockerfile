# syntax=docker/dockerfile:1
# Migration job (D27): one EF Core bundle per service (dotnet ef migrations bundle), applied in sequence at startup.
# Build context: repository root.   docker build -f docker/migrations/Dockerfile .
# Base images are pinned by digest (D6).

FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:2a660309f71c98a08ed4f643fa97af262918c1ceb692121c05b08ad9b5e36e01 AS build
# Directory has a second, read-only context (system role, D3): its migrations belong to DirectoryDbContext (--context).
# dotnet-ef is aligned with the EF Core version of Directory.Packages.props.
ARG EF_TOOL_VERSION=10.0.6
RUN dotnet tool install --global dotnet-ef --version ${EF_TOOL_VERSION}
ENV PATH="${PATH}:/root/.dotnet/tools"
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY Healthy.Shared/src Healthy.Shared/src
COPY Healthy.Patient/src Healthy.Patient/src
COPY Healthy.Staff/src Healthy.Staff/src
COPY Healthy.Billing/src Healthy.Billing/src
COPY Healthy.Inventory/src Healthy.Inventory/src
COPY Healthy.MedicalRecords/src Healthy.MedicalRecords/src
COPY Healthy.Appointment/src Healthy.Appointment/src
COPY Healthy.Notification/src Healthy.Notification/src
COPY Healthy.Directory/src Healthy.Directory/src
COPY Healthy.Compliance/src Healthy.Compliance/src
RUN set -e; \
    for s in Patient Staff Billing Inventory MedicalRecords Appointment Notification Directory Compliance; do \
      context=""; if [ "$s" = "Directory" ]; then context="--context DirectoryDbContext"; fi; \
      dotnet restore Healthy.$s/src/Healthy.$s.Api/Healthy.$s.Api.csproj; \
      dotnet ef migrations bundle \
        --project Healthy.$s/src/Healthy.$s.Infrastructure/Healthy.$s.Infrastructure.csproj \
        --startup-project Healthy.$s/src/Healthy.$s.Api/Healthy.$s.Api.csproj \
        $context --configuration Release --force --output /bundles/efbundle-$s; \
    done

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4 AS final
WORKDIR /app
COPY --from=build /bundles ./bundles
COPY docker/migrations/run-migrations.sh ./run-migrations.sh
# The bundles extract their native libraries at startup: a writable directory is needed for the non-root user.
# Development: the startup projects require an Authority outside Development, which is irrelevant for a migration.
ENV DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp/bundle-extract \
    ASPNETCORE_ENVIRONMENT=Development
USER $APP_UID
ARG VERSION=dev
ARG REVISION=unknown
LABEL org.opencontainers.image.title="healthy-migrations" \
      org.opencontainers.image.source="https://github.com/Shaykh/Healthy" \
      org.opencontainers.image.revision="${REVISION}" \
      org.opencontainers.image.version="${VERSION}"
ENTRYPOINT ["/bin/sh", "/app/run-migrations.sh"]
