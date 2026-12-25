#!/usr/bin/env python3
"""Génère les realms Keycloak de recette à partir de ceux de développement (docker/keycloak/).

Différences avec le développement (itération 13, D13) :
  - aucun utilisateur de développement : seuls subsistent les comptes de service des clients d'administration ;
  - pas de client `healthy-e2e` (mot de passe direct, développement seulement) ;
  - URL de redirection des applications web : hôtes de recette (https) ;
  - secrets des clients d'administration : variables d'environnement de Keycloak (${HEALTHY_KC_STAFF_ADMIN_SECRET},
    ${HEALTHY_KC_PATIENT_ADMIN_SECRET}), substituées à l'import ; aucun secret dans le dépôt ;
  - realm `professionals` : trois comptes de recette (administrateur, vérificateur, support de la plateforme), mot de passe
    ${HEALTHY_RECETTE_PASSWORD} (secret Kubernetes) ;
  - clés d'accès (realm `professionals`) : identifiant de partie de confiance = nom d'hôte du Keycloak de recette
    (`localhost` en développement, itération 16, D16) ;
  - `sslRequired` = external (le TLS est terminé par l'Ingress).

Usage : python deploy/scripts/build-recette-realms.py [--check]   (--check : échoue si les fichiers versionnés diffèrent)
"""
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE = ROOT / "docker" / "keycloak"
TARGET = ROOT / "deploy" / "k8s" / "base" / "keycloak"
DOMAIN = "recette.seneya.local"
KEYCLOAK_HOST = f"auth.{DOMAIN}"
APP_URLS = {
    "healthy-backoffice": [f"https://backoffice.{DOMAIN}"],
    "healthy-pro-web": [f"https://pro.{DOMAIN}"],
    "healthy-patient-web": [f"https://patient.{DOMAIN}"],
}
SECRETS = {
    "healthy-staff-admin": "${HEALTHY_KC_STAFF_ADMIN_SECRET}",
    "healthy-patient-admin": "${HEALTHY_KC_PATIENT_ADMIN_SECRET}",
}
RECETTE_ACCOUNTS = [
    ("recette-admin", "Recette", "Administrateur", "platform_admin"),
    ("recette-verifier", "Recette", "Verificateur", "verifier"),
    ("recette-support", "Recette", "Support", "support"),
]


def transform(name: str) -> dict:
    realm = json.loads((SOURCE / f"realm-{name}.json").read_text(encoding="utf-8"))
    realm["sslRequired"] = "external"
    realm["users"] = [u for u in realm.get("users", []) if "serviceAccountClientId" in u]
    realm["clients"] = [c for c in realm["clients"] if c["clientId"] != "healthy-e2e"]
    for client in realm["clients"]:
        cid = client["clientId"]
        if cid in APP_URLS:
            origins = APP_URLS[cid]
            client["redirectUris"] = [o + "/*" for o in origins]
            client["webOrigins"] = origins
            client.setdefault("attributes", {})["post.logout.redirect.uris"] = "##".join(o + "/*" for o in origins)
        if cid in SECRETS:
            client["secret"] = SECRETS[cid]
    if name == "professionals":
        realm["webAuthnPolicyPasswordlessRpId"] = KEYCLOAK_HOST
        for username, first, last, role in RECETTE_ACCOUNTS:
            realm["users"].append(
                {
                    "username": username,
                    "enabled": True,
                    "emailVerified": True,
                    "email": f"{username}@{DOMAIN}",
                    "firstName": first,
                    "lastName": last,
                    "credentials": [{"type": "password", "value": "${HEALTHY_RECETTE_PASSWORD}", "temporary": False}],
                    "realmRoles": ["default-roles-professionals", role],
                }
            )
    return realm


def render(realm: dict) -> str:
    return json.dumps(realm, indent=2, ensure_ascii=False) + "\n"


def main() -> int:
    check = "--check" in sys.argv
    failed = False
    for name in ("patients", "professionals"):
        text = render(transform(name))
        path = TARGET / f"realm-{name}.json"
        if check:
            if not path.exists() or path.read_bytes() != text.encode("utf-8"):
                print(f"{path} is out of date: run python deploy/scripts/build-recette-realms.py", file=sys.stderr)
                failed = True
        else:
            TARGET.mkdir(parents=True, exist_ok=True)
            path.write_bytes(text.encode("utf-8"))
            print(f"written {path}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
