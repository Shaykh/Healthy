# syntax=docker/dockerfile:1
# Keycloak image of the platform (D15): the SMS one-time-password authenticator (Healthy.Keycloak) is built with the versioned
# Maven wrapper, then copied into /opt/keycloak/providers and registered by "kc.sh build".
# Build context: repository root.   docker build -f docker/keycloak/Dockerfile .
# Base images are pinned by digest (D6). The Keycloak version must match keycloak.version in the pom.xml (26.8.x).

FROM eclipse-temurin:21-jdk@sha256:c861c938f5ca89b5f2c22ac53d1dc270a1b029bace4fbccb6aa7966d569656d0 AS build
WORKDIR /src
COPY Healthy.Keycloak/healthy-keycloak-sms-otp/.mvn .mvn
# The wrapper is copied with an explicit mode: a checkout that lost the executable bit (commit from Windows) must not break the build.
COPY --chmod=0755 Healthy.Keycloak/healthy-keycloak-sms-otp/mvnw ./
COPY Healthy.Keycloak/healthy-keycloak-sms-otp/pom.xml ./
# Unit tests run in the "keycloak" CI job; the integration tests need Docker and are not part of the image build.
RUN ./mvnw -B -q dependency:go-offline -DskipTests || true
COPY Healthy.Keycloak/healthy-keycloak-sms-otp/src src
# Tokens and fonts of the design system served by the seneya-pro login theme (pom.xml resolves them as ../../Healthy.DesignSystem).
COPY Healthy.DesignSystem/dist/css /Healthy.DesignSystem/dist/css
COPY Healthy.DesignSystem/fonts /Healthy.DesignSystem/fonts
RUN ./mvnw -B -DskipTests package

FROM quay.io/keycloak/keycloak:26.8.4@sha256:d6fa62cdbf02f731d58ecc23d26dc90d3696a7bd839d6452189ad19b454bb165
COPY --from=build /src/target/healthy-keycloak-sms-otp.jar /opt/keycloak/providers/
# Build-time options: the SPI is registered here, the realms are imported at start (docker-compose).
RUN /opt/keycloak/bin/kc.sh build
# Non-root user of the base image (uid 1000, "keycloak"), stated explicitly: the image never runs as root (semgrep missing-user-entrypoint).
USER 1000
ENTRYPOINT ["/opt/keycloak/bin/kc.sh"]
