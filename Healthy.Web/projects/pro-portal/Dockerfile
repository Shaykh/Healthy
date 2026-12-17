# syntax=docker/dockerfile:1
# Image of the Angular professional portal application. Build context: repository root.   docker build -f Healthy.Web/projects/pro-portal/Dockerfile .
# Base images are pinned by digest (D6). nginx-unprivileged runs as a non-root user (D28).

FROM node:24-alpine@sha256:116b800c3754b440ee0aa3ed2f20f5bf3d99a554bfd9adeea09ea8017f6e85f5 AS build
# The charter (Healthy.DesignSystem) is a sibling of the workspace: stylesheets (dist/), web fonts and logos are read at build time.
# `npm ci` runs scripts/copy-design-system.mjs (postinstall), which needs the charter resources and the script.
WORKDIR /repo/Healthy.Web
COPY Healthy.DesignSystem/dist/ /repo/Healthy.DesignSystem/dist/
COPY Healthy.DesignSystem/fonts/web/ /repo/Healthy.DesignSystem/fonts/web/
COPY Healthy.DesignSystem/assets/logos/ /repo/Healthy.DesignSystem/assets/logos/
COPY Healthy.Web/package.json Healthy.Web/package-lock.json ./
COPY Healthy.Web/scripts/ ./scripts/
RUN npm ci
COPY Healthy.Web/ ./
RUN npx ng build pro-portal

FROM nginxinc/nginx-unprivileged:alpine@sha256:b5047b9b76845eac124358373c6852377c52e4b05834a47647e955dd91cb8f1e AS final
# Alpine packages of the base image are upgraded at build time: the pinned base image lags behind the security fixes
# of Alpine (Trivy blocks CRITICAL and HIGH vulnerabilities that have a fix, D12). Back to the non-root user afterwards.
# APK_REFRESH (date of the build, passed by the images workflow) is part of the cache key of this layer: a cached layer
# (GHA cache) is reused on the same day only, so a security fix published by Alpine since is picked up by the next build.
ARG APK_REFRESH=local
USER root
RUN echo "apk refresh: ${APK_REFRESH}" && apk upgrade --no-cache
USER 101
COPY Healthy.Web/projects/pro-portal/docker/nginx.conf /etc/nginx/conf.d/default.conf
COPY --chmod=755 Healthy.Web/projects/pro-portal/docker/40-env.sh /docker-entrypoint.d/40-env.sh
COPY --from=build /repo/Healthy.Web/dist/pro-portal/browser /usr/share/nginx/html
EXPOSE 8080
ARG VERSION=dev
ARG REVISION=unknown
LABEL org.opencontainers.image.title="healthy-pro-portal" \
      org.opencontainers.image.source="https://github.com/Shaykh/Healthy" \
      org.opencontainers.image.revision="${REVISION}" \
      org.opencontainers.image.version="${VERSION}"
HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=5 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/health/live || exit 1
