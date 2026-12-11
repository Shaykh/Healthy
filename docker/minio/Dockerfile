# Iteration 12 (D5): MinIO built from the sources of a pinned release tag (GNU AGPLv3, internal use, decision C10).
# The upstream minio/minio images are no longer published (repository archived in April 2026), so the image is built here.
# Stage 1: official Go image pinned by digest; the tag requires Go 1.24.8 (go.mod "toolchain go1.24.8").
FROM golang:1.24.8-alpine@sha256:3d78beb141d98f42337f1252ecf2a5f20374109929a4c3f6817f9e4179cc0ae5 AS build

ARG MINIO_RELEASE=RELEASE.2025-10-15T17-29-55Z

ENV CGO_ENABLED=0 GOFLAGS=-trimpath

RUN apk add --no-cache git ca-certificates

WORKDIR /src
RUN git clone --quiet --depth 1 --branch "${MINIO_RELEASE}" https://github.com/minio/minio.git .

# Same version and commit metadata as the upstream build (buildscripts/gen-ldflags.go takes the timestamp of the tag, e.g. 2025-10-15T17-29-55Z);
# the build fails when the flags cannot be generated, instead of silently producing a "DEVELOPMENT.GOGET" binary.
RUN set -e;     flags="$(MINIO_RELEASE=RELEASE go run buildscripts/gen-ldflags.go "${MINIO_RELEASE#RELEASE.}")";     test -n "${flags}";     go build -ldflags "${flags}" -o /out/minio .

# Stage 2: minimal runtime image pinned by digest (wget is used by the health check), non-root user.
FROM alpine:3.22@sha256:49340b346798875b5592e5d420241f2f9cfba5f47e62ebb1446a1b34734e898f

LABEL org.opencontainers.image.title="healthy-minio" \
      org.opencontainers.image.description="MinIO RELEASE.2025-10-15T17-29-55Z built from source (GNU AGPLv3, internal use)" \
      org.opencontainers.image.licenses="AGPL-3.0-only"

RUN apk add --no-cache ca-certificates \
    && addgroup -S -g 10001 minio \
    && adduser -S -u 10001 -G minio -h /data minio \
    && mkdir -p /data \
    && chown minio:minio /data

COPY --from=build /out/minio /usr/bin/minio

USER 10001:10001
VOLUME ["/data"]
EXPOSE 9000 9001

HEALTHCHECK --interval=5s --timeout=3s --retries=10 --start-period=5s \
  CMD wget -q -O /dev/null http://127.0.0.1:9000/minio/health/ready || exit 1

ENTRYPOINT ["/usr/bin/minio"]
CMD ["server", "/data", "--console-address", ":9001"]
