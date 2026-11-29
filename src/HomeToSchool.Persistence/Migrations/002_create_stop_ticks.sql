-- Stops a driver has marked as done: one row for each stop, gone again if the mark is taken back.
-- Deleting a run takes its marks with it.

CREATE TABLE stop_ticks (
    "RunId" uuid NOT NULL,
    "RouteNumber" integer NOT NULL,
    "StopIndex" integer NOT NULL,
    "DoneAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_stop_ticks" PRIMARY KEY ("RunId", "RouteNumber", "StopIndex"),
    CONSTRAINT "FK_stop_ticks_plan_runs_RunId" FOREIGN KEY ("RunId") REFERENCES plan_runs ("Id") ON DELETE CASCADE
);
