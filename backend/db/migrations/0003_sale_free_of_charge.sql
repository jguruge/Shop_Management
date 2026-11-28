START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111031914_SaleFreeOfCharge') THEN
    ALTER TABLE "Sales" ADD "ApprovedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111031914_SaleFreeOfCharge') THEN
    ALTER TABLE "Sales" ADD "IsFreeOfCharge" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111031914_SaleFreeOfCharge') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261111031914_SaleFreeOfCharge', '10.0.14');
    END IF;
END $EF$;
COMMIT;

