-- Compléments de la base HealthyPayment (itération 17, D1 et D15), exécutés par init.sh en superutilisateur
-- après la création de la base : droits du rôle système. Les droits sur les vues de supervision sont accordés par la
-- migration de Payment, seulement si le rôle existe déjà.
GRANT CONNECT ON DATABASE "HealthyPayment" TO healthy_payment_system;
GRANT USAGE ON SCHEMA public TO healthy_payment_system;
