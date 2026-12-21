-- Compléments de la base HealthyAppointment (itération 15, D3 et D5), exécutés par init.sh en superutilisateur
-- après la création de la base : extension btree_gist (contrainte d'exclusion sur les périodes occupées d'un praticien)
-- et droits du rôle système. La migration d'Appointment la crée aussi (IF NOT EXISTS) : sans effet si elle existe déjà.
CREATE EXTENSION IF NOT EXISTS btree_gist;

GRANT CONNECT ON DATABASE "HealthyAppointment" TO healthy_appointment_system;
GRANT USAGE ON SCHEMA public TO healthy_appointment_system;
