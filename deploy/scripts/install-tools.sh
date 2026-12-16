#!/usr/bin/env bash
# Installe kubectl, kustomize, kubeconform et flux (binaires officiels à somme SHA-256 vérifiée) dans ~/.local/bin, sans sudo.
# Utilisé sous WSL pour le poste de recette et par le job `k8s` de ci.yml. Les sommes sont épinglées ici : une mise à jour de version
# remplace la version ET la somme (publiée avec la version : kustomize checksums.txt, kubeconform CHECKSUMS, flux *_checksums.txt, kubectl .sha256).
# Usage : bash deploy/scripts/install-tools.sh [kubectl] [kustomize] [kubeconform] [flux]   (défaut : les quatre)
set -euo pipefail

KUBECTL_VERSION=v1.37.4
KUBECTL_SHA256=dbb78632a3ce9f64c5dbe98bf4200d3063ef67f806745cdf95caf0e1497f4ca8
KUSTOMIZE_VERSION=v5.8.3
KUSTOMIZE_SHA256=cb9e31198d3f63b44848bd0afc4c8efc56e6cfef9c93a4a39a211940e6decd61
KUBECONFORM_VERSION=v0.8.0
KUBECONFORM_SHA256=9bc2bffbf71f261128533edaf912153948b7ff238f9a531ae6d34466ec287883
FLUX_VERSION=2.10.2
FLUX_SHA256=bb8d4e122bbd22224ecbbd519e0ef65d74e2468410f4293ad56926d1db769544

BIN="${HOME}/.local/bin"
TMP="$(mktemp -d)"
trap 'rm -rf "${TMP}"' EXIT
mkdir -p "${BIN}"

fetch() { # fetch <url> <somme> <fichier>
  curl -fsSL --retry 3 -o "${TMP}/$3" "$1"
  echo "$2  ${TMP}/$3" | sha256sum --check --status || { echo "Checksum mismatch for $3" >&2; exit 1; }
}

install_kubectl() {
  fetch "https://dl.k8s.io/release/${KUBECTL_VERSION}/bin/linux/amd64/kubectl" "${KUBECTL_SHA256}" kubectl
  install -m 0755 "${TMP}/kubectl" "${BIN}/kubectl"
}
install_kustomize() {
  fetch "https://github.com/kubernetes-sigs/kustomize/releases/download/kustomize%2F${KUSTOMIZE_VERSION}/kustomize_${KUSTOMIZE_VERSION}_linux_amd64.tar.gz" "${KUSTOMIZE_SHA256}" kustomize.tgz
  tar -xzf "${TMP}/kustomize.tgz" -C "${TMP}" kustomize
  install -m 0755 "${TMP}/kustomize" "${BIN}/kustomize"
}
install_kubeconform() {
  fetch "https://github.com/yannh/kubeconform/releases/download/${KUBECONFORM_VERSION}/kubeconform-linux-amd64.tar.gz" "${KUBECONFORM_SHA256}" kubeconform.tgz
  tar -xzf "${TMP}/kubeconform.tgz" -C "${TMP}" kubeconform
  install -m 0755 "${TMP}/kubeconform" "${BIN}/kubeconform"
}
install_flux() {
  fetch "https://github.com/fluxcd/flux2/releases/download/v${FLUX_VERSION}/flux_${FLUX_VERSION}_linux_amd64.tar.gz" "${FLUX_SHA256}" flux.tgz
  tar -xzf "${TMP}/flux.tgz" -C "${TMP}" flux
  install -m 0755 "${TMP}/flux" "${BIN}/flux"
}

tools=("$@")
[ ${#tools[@]} -gt 0 ] || tools=(kubectl kustomize kubeconform flux)
for t in "${tools[@]}"; do
  echo "Installing ${t}"
  "install_${t}"
done
echo "Installed in ${BIN} (add it to PATH if needed)"
