#!/bin/sh
# Applique en séquence les migrations des 10 services (Directory et Compliance : itération 12 ; Payment : itération 17) (une base PostgreSQL par service).
# Itération 09, D2 : les migrations s'exécutent sous healthy_migrator (propriétaire des bases et des tables), jamais sous le superutilisateur.
# Variables : POSTGRES_HOST (défaut postgres), POSTGRES_PORT (5432), HEALTHY_DB_MIGRATOR_USER (healthy_migrator),
# HEALTHY_DB_MIGRATOR_PASSWORD (obligatoire : aucune valeur par défaut dans ce script).
set -eu

host="${POSTGRES_HOST:-postgres}"
port="${POSTGRES_PORT:-5432}"
user="${HEALTHY_DB_MIGRATOR_USER:-healthy_migrator}"
password="${HEALTHY_DB_MIGRATOR_PASSWORD:?HEALTHY_DB_MIGRATOR_PASSWORD is required}"

# Le bundle construit l'hôte du projet de démarrage pour créer le DbContext : la configuration (chaînes de connexion) doit donc
# exister, même si l'option --connection fixe la base réellement migrée. Aucune connexion au courtier n'est ouverte.
export ConnectionStrings__RabbitMQ="amqp://guest:guest@rabbitmq:5672/"
# Directory déclare aussi la chaîne du rôle système (lecture seule) : valeur factice, aucune connexion n'est ouverte avec elle.
export ConnectionStrings__DirectorySystem="Host=${host};Port=${port};Database=HealthyDirectory;Username=healthy_directory_system;Password=unused"
# Appointment déclare de même la chaîne de son rôle système (lecture seule) : valeur factice.
export ConnectionStrings__AppointmentSystem="Host=${host};Port=${port};Database=HealthyAppointment;Username=healthy_appointment_system;Password=unused"
# Payment (itération 17) : chaîne du rôle système et réglages exigés au démarrage de l'hôte, factices (aucune connexion, aucune notification).
export ConnectionStrings__PaymentSystem="Host=${host};Port=${port};Database=HealthyPayment;Username=healthy_payment_system;Password=unused"
export Payment__Provider=Simulator
export Payment__Webhook__Secret=unused

for service in Patient Staff Billing Inventory MedicalRecords Appointment Notification Directory Compliance Payment; do
  connection="Host=${host};Port=${port};Database=Healthy${service};Username=${user};Password=${password}"
  echo "Applying migrations for ${service}"
  ConnectionStrings__DefaultConnection="${connection}" /app/bundles/efbundle-"${service}" --connection "${connection}"
done

echo "All migrations applied"
