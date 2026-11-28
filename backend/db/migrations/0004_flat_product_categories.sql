START TRANSACTION;
DO $EF$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111100000_FlatProductCategories') THEN
    UPDATE "Categories" SET "ParentId" = NULL WHERE "ParentId" IS NOT NULL;
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ('20261111100000_FlatProductCategories', '10.0.14');
  END IF;
END $EF$;
COMMIT;
