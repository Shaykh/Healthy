#!/bin/sh
# Initialisation de PostgreSQL au premier démarrage du conteneur (dossier /docker-entrypoint-initdb.d).
# Itération 09, D2 : deux rôles communs aux bases (7 à l'origine, 9 avec Directory et Compliance, itération 12).
#   - healthy_migrator : propriétaire des bases, des schémas et des tables, utilisé par les migrations ;
#   - healthy_app      : rôle des services, ni SUPERUSER ni BYPASSRLS, donc soumis à la RLS.
# Les mots de passe viennent de l'environnement du conteneur : un fichier .sql ne peut pas lire l'environnement,
# d'où ce script qui les transmet à psql sous forme de variables (:'nom').
# Le superutilisateur du conteneur (POSTGRES_USER) ne sert qu'à cette initialisation.
set -e

: "${HEALTHY_DB_APP_PASSWORD:?HEALTHY_DB_APP_PASSWORD is required}"
: "${HEALTHY_DB_MIGRATOR_PASSWORD:?HEALTHY_DB_MIGRATOR_PASSWORD is required}"
: "${HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD:?HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD is required}"
: "${HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD:?HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD is required}"
: "${HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD:?HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD is required}"

sql_dir="/opt/healthy/postgres"

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres \
  -v app_password="$HEALTHY_DB_APP_PASSWORD" \
  -v migrator_password="$HEALTHY_DB_MIGRATOR_PASSWORD" \
  -v directory_system_password="$HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD" \
  -v appointment_system_password="$HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD" \
  -v payment_system_password="$HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD" \
  -f "$sql_dir/init.sql"

for database in HealthyPatient HealthyStaff HealthyBilling HealthyInventory HealthyMedicalRecords HealthyAppointment HealthyNotification HealthyDirectory HealthyCompliance HealthyPayment; do
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres \
    -v database="$database" \
    -f "$sql_dir/init-database.sql"
done

# Itération 12 (D3, D17) : extensions PostGIS, unaccent et pg_trgm de Directory, droits du rôle système (superutilisateur requis pour postgis).
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname HealthyDirectory -f "$sql_dir/init-directory.sql"

# Itération 15 (D5) : extension btree_gist d'Appointment (contrainte d'exclusion des périodes occupées) et droits du rôle système.
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname HealthyAppointment -f "$sql_dir/init-appointment.sql"

# Itération 17 (D15) : droits du rôle système de Payment (vues de supervision).
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname HealthyPayment -f "$sql_dir/init-payment.sql"
