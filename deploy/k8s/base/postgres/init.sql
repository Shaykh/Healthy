-- Rôles PostgreSQL de la plateforme (itération 09, D2). Exécuté par init.sh, qui fournit les variables psql
-- app_password et migrator_password (voir docker/postgres/init.sh).
--
-- healthy_migrator : propriétaire des bases, des schémas et des tables ; utilisé par les migrations EF Core.
-- healthy_app      : rôle des services ; sans SUPERUSER ni BYPASSRLS (un superutilisateur ou un propriétaire contourne la RLS),
--                    il n'a que les droits de lecture et d'écriture accordés dans init-database.sql.
CREATE ROLE healthy_migrator LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'migrator_password';
CREATE ROLE healthy_app LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'app_password';
-- healthy_directory_system (itération 12, D3) : rôle de lecture « système » réservé à Directory, circonscrit à la vue
-- pending_establishment_verifications (file des établissements à vérifier, sans donnée personnelle) ; sans SUPERUSER ni BYPASSRLS.
-- Ses droits sont accordés par la migration de Directory ; sa connexion est la seule exception à l'isolation par établissement
-- (test d'architecture de Directory).
CREATE ROLE healthy_directory_system LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'directory_system_password';
-- healthy_appointment_system (itération 15, D5) : rôle de lecture « système » réservé à Appointment, circonscrit à la vue
-- professional_availability_windows (plages d'un praticien dans tous ses établissements, pour refuser un chevauchement, RG-033) ; sans SUPERUSER ni BYPASSRLS.
-- Ses droits sont accordés par la migration d'Appointment ; sa connexion est la seule exception à l'isolation par établissement
-- (test d'architecture d'Appointment).
CREATE ROLE healthy_appointment_system LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'appointment_system_password';
-- healthy_payment_system (itération 17, D15) : rôle de lecture « système » réservé à Payment, circonscrit aux vues de supervision
-- platform_payments, platform_refunds et platform_payment_events (sans nom de patient) ; sans SUPERUSER ni BYPASSRLS.
-- Ses droits sont accordés par la migration de Payment : le rôle doit exister AVANT elle.
CREATE ROLE healthy_payment_system LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'payment_system_password';
