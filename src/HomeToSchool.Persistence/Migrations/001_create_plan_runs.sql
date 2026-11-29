-- Saved runs: one row each, with the headline figures in columns and the rest as JSON.
--
-- A database made before migrations existed already has this table, because the app
-- used to create it itself. So this script only creates what is missing, and an older
-- database is taken on as it stands.

CREATE TABLE IF NOT EXISTS plan_runs (
    "Id" uuid NOT NULL,
    "CreatedAtUtc" timestamp with time zone NOT NULL,
    "Name" character varying(120) NOT NULL,
    "Pupils" integer NOT NULL,
    "PupilsAssigned" integer NOT NULL,
    "VehiclesUsed" integer NOT NULL,
    "DailyCost" numeric(12,2) NOT NULL,
    "DailySaving" numeric(12,2) NOT NULL,
    "TravelSource" character varying(100) NOT NULL,
    "ScenarioJson" text NOT NULL,
    "OptionsJson" text NOT NULL,
    "ResultJson" text NOT NULL,
    CONSTRAINT "PK_plan_runs" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_plan_runs_CreatedAtUtc" ON plan_runs ("CreatedAtUtc");
