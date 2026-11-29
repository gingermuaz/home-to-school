-- Links to drivers' run sheets. A link is recorded under the hash of its token, never
-- the token itself, so nothing in this table would open a sheet.
-- Deleting a run takes its links with it.

CREATE TABLE sheet_links (
    "TokenHash" character varying(64) NOT NULL,
    "RunId" uuid NOT NULL,
    "RouteNumber" integer NOT NULL,
    "ExpiresAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_sheet_links" PRIMARY KEY ("TokenHash"),
    CONSTRAINT "FK_sheet_links_plan_runs_RunId" FOREIGN KEY ("RunId") REFERENCES plan_runs ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_sheet_links_RunId" ON sheet_links ("RunId");
