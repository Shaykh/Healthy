-- Compléments de la base HealthyDirectory (itération 12, D3 et D17), exécutés par init.sh en superutilisateur
-- après la création de la base : extensions (postgis exige un superutilisateur) et droits du rôle système.
-- Une migration ne peut pas créer postgis sous healthy_migrator ; ses CREATE EXTENSION IF NOT EXISTS sont alors sans effet.
CREATE EXTENSION IF NOT EXISTS postgis;
CREATE EXTENSION IF NOT EXISTS unaccent;
CREATE EXTENSION IF NOT EXISTS pg_trgm;

GRANT CONNECT ON DATABASE "HealthyDirectory" TO healthy_directory_system;
GRANT USAGE ON SCHEMA public TO healthy_directory_system;
