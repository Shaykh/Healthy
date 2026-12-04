#!/bin/sh
# Initialisation de PostgreSQL au premier démarrage du conteneur (dossier /docker-entrypoint-initdb.d).
# Itération 09, D2 : deux rôles communs aux 7 bases.
#   - healthy_migrator : propriétaire des bases, des schémas et des tables, utilisé par les migrations ;
#   - healthy_app      : rôle des services, ni SUPERUSER ni BYPASSRLS, donc soumis à la RLS.
# Les mots de passe viennent de l'environnement du conteneur : un fichier .sql ne peut pas lire l'environnement,
# d'où ce script qui les transmet à psql sous forme de variables (:'nom').
# Le superutilisateur du conteneur (POSTGRES_USER) ne sert qu'à cette initialisation.
set -e

: "${HEALTHY_DB_APP_PASSWORD:?HEALTHY_DB_APP_PASSWORD is required}"
: "${HEALTHY_DB_MIGRATOR_PASSWORD:?HEALTHY_DB_MIGRATOR_PASSWORD is required}"

sql_dir="/opt/healthy/postgres"

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres \
  -v app_password="$HEALTHY_DB_APP_PASSWORD" \
  -v migrator_password="$HEALTHY_DB_MIGRATOR_PASSWORD" \
  -f "$sql_dir/init.sql"

for database in HealthyPatient HealthyStaff HealthyBilling HealthyInventory HealthyMedicalRecords HealthyAppointment HealthyNotification; do
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres \
    -v database="$database" \
    -f "$sql_dir/init-database.sql"
done
