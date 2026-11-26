#!/bin/sh
# Applique en séquence les migrations des 7 services (une base PostgreSQL par service).
# Variables : POSTGRES_HOST (défaut postgres), POSTGRES_PORT (5432), POSTGRES_USER (postgres), POSTGRES_PASSWORD (postgres).
set -eu

host="${POSTGRES_HOST:-postgres}"
port="${POSTGRES_PORT:-5432}"
user="${POSTGRES_USER:-postgres}"
password="${POSTGRES_PASSWORD:-postgres}"

# Le bundle construit l'hôte du projet de démarrage pour créer le DbContext : la configuration (chaînes de connexion) doit donc
# exister, même si l'option --connection fixe la base réellement migrée. Aucune connexion au courtier n'est ouverte.
export ConnectionStrings__RabbitMQ="amqp://guest:guest@rabbitmq:5672/"

for service in Patient Staff Billing Inventory MedicalRecords Appointment Notification; do
  connection="Host=${host};Port=${port};Database=Healthy${service};Username=${user};Password=${password}"
  echo "Applying migrations for ${service}"
  ConnectionStrings__DefaultConnection="${connection}" /app/bundles/efbundle-"${service}" --connection "${connection}"
done

echo "All migrations applied"
