# Iteration 12 (D5): MinIO built from the sources of a pinned release tag (GNU AGPLv3, internal use, decision C10).
# The upstream minio/minio images are no longer published (repository archived in April 2026), so the image is built here.
# Stage 1: official Go image pinned by digest. The tag declares Go 1.24.8, but no newer MinIO release exists: the binary is
# built with a maintained toolchain (Go 1.26) and the vulnerable dependencies reported by Trivy are bumped below (images
# workflow, December 2026). GOTOOLCHAIN=local: the toolchain of the image is used, never a downloaded one.
FROM golang:1.26-alpine@sha256:d34389256c71ba781b9caf896befc399bc5327885fe91de8d3edf449a6c04b2c AS build

ARG MINIO_RELEASE=RELEASE.2025-10-15T17-29-55Z

ENV CGO_ENABLED=0 GOFLAGS=-trimpath GOTOOLCHAIN=local

RUN apk add --no-cache git ca-certificates

WORKDIR /src
RUN git clone --quiet --depth 1 --branch "${MINIO_RELEASE}" https://github.com/minio/minio.git .

# Security bumps of the dependencies of the archived tag, pinned to exact versions (reproducible build). "go mod tidy -e"
# tolerates a broken test-only import of a third-party module (go-openapi/testify), absent from the binary.
# To be reviewed whenever the Trivy scan reports a new fixed vulnerability in usr/bin/minio.
RUN go get \
      github.com/apache/thrift@v0.24.0 \
      github.com/buger/jsonparser@v1.1.2 \
      github.com/go-jose/go-jose/v4@v4.1.9 \
      github.com/go-openapi/swag@v0.27.1 \
      github.com/go-openapi/swag/yamlutils@v0.27.1 \
      github.com/klauspost/compress@v1.20.2 \
      github.com/prometheus/prometheus@v0.311.3 \
      github.com/rabbitmq/amqp091-go@v1.13.0 \
      go.opentelemetry.io/otel/sdk@v1.48.0 \
      golang.org/x/crypto@v0.62.0 \
      golang.org/x/net@v0.65.0 \
      golang.org/x/text@v0.45.0 \
      google.golang.org/grpc@v1.86.0 \
    && go mod tidy -e

# Same version and commit metadata as the upstream build (buildscripts/gen-ldflags.go takes the timestamp of the tag, e.g. 2025-10-15T17-29-55Z);
# the build fails when the flags cannot be generated, instead of silently producing a "DEVELOPMENT.GOGET" binary.
RUN set -e;     flags="$(MINIO_RELEASE=RELEASE go run buildscripts/gen-ldflags.go "${MINIO_RELEASE#RELEASE.}")";     test -n "${flags}";     go build -ldflags "${flags}" -o /out/minio .

# Stage 2: minimal runtime image pinned by digest (wget is used by the health check), non-root user.
FROM alpine:3.22@sha256:49340b346798875b5592e5d420241f2f9cfba5f47e62ebb1446a1b34734e898f

LABEL org.opencontainers.image.title="healthy-minio" \
      org.opencontainers.image.description="MinIO RELEASE.2025-10-15T17-29-55Z built from source (GNU AGPLv3, internal use)" \
      org.opencontainers.image.licenses="AGPL-3.0-only"

# "apk upgrade": the alpine:3.22 image is not rebuilt for every security fix of its packages (busybox, OpenSSL).
# APK_REFRESH (date of the build, passed by the images workflow) is part of the cache key of this layer: a cached layer
# (GHA cache) is reused on the same day only, so a security fix published by Alpine since is picked up by the next build.
ARG APK_REFRESH=local
RUN echo "apk refresh: ${APK_REFRESH}" \
    && apk upgrade --no-cache \
    && apk add --no-cache ca-certificates \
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
