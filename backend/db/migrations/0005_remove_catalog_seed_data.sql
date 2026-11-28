START TRANSACTION;
DO $EF$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111103000_RemoveCatalogSeedData') THEN
    DELETE FROM "ProductTypes" WHERE "Name" IN ('Engine Oil', 'Gear Oil', 'ATF / Coolant / Brake Fluid', 'Grease', 'Oil Filter', 'Brake Pad', 'Battery', 'Spark Plug');
    DELETE FROM "Categories" WHERE "Name" IN ('Lubricants (Caltex)', 'Engine Oil', 'Petrol Engine Oil', 'Diesel Engine Oil', 'Motorcycle Oil (4T / 2T)', 'Gear Oil', 'Automatic Transmission Fluid (ATF)', 'Grease', 'Coolant', 'Brake Fluid', 'Spare Parts', 'Engine Parts', 'Filters (Oil / Air / Fuel / Cabin)', 'Brake System', 'Suspension & Steering', 'Electrical (Batteries, Bulbs, Plugs)', 'Clutch & Transmission', 'Belts & Hoses', 'Body Parts', 'Accessories');
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ('20261111103000_RemoveCatalogSeedData', '10.0.14');
  END IF;
END $EF$;
COMMIT;
