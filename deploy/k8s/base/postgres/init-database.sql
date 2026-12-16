-- Création d'une base de service et de ses droits (itération 09, D2). Exécuté par init.sh, une fois par base,
-- avec la variable psql database.
CREATE DATABASE :"database" OWNER healthy_migrator;
GRANT CONNECT ON DATABASE :"database" TO healthy_app;

\connect :"database"

ALTER SCHEMA public OWNER TO healthy_migrator;
GRANT USAGE ON SCHEMA public TO healthy_app;

-- Objets futurs : tables et séquences créées par healthy_migrator (migrations).
ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO healthy_app;
ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO healthy_app;
