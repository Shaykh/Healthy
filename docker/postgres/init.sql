-- Rôles PostgreSQL de la plateforme (itération 09, D2). Exécuté par init.sh, qui fournit les variables psql
-- app_password et migrator_password (voir docker/postgres/init.sh).
--
-- healthy_migrator : propriétaire des bases, des schémas et des tables ; utilisé par les migrations EF Core.
-- healthy_app      : rôle des services ; sans SUPERUSER ni BYPASSRLS (un superutilisateur ou un propriétaire contourne la RLS),
--                    il n'a que les droits de lecture et d'écriture accordés dans init-database.sql.
CREATE ROLE healthy_migrator LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'migrator_password';
CREATE ROLE healthy_app LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'app_password';
