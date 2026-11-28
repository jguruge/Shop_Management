START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" DROP CONSTRAINT "FK_Products_Categories_CategoryId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" DROP CONSTRAINT "FK_Sales_Customers_CustomerId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" DROP COLUMN "PaymentMethod";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" DROP COLUMN "CreatedAt";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" DROP COLUMN "UpdatedAt";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" DROP COLUMN "Phone";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" RENAME COLUMN "TotalAmount" TO "Total";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" RENAME COLUMN "Price" TO "SellingPrice";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "ApprovalPinHash" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "CreatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "FailedLoginCount" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "LockoutEnd" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "Mobile" character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "MustChangePassword" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Users" ADD "UpdatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "BalanceAmount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "CreatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "Discount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "Notes" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "PaidAmount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "ReturnedAmount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "SaleDate" timestamp with time zone NOT NULL DEFAULT TIMESTAMPTZ '-infinity';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "SaleNo" character varying(30) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "SellerId" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "Status" character varying(30) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "Subtotal" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "UpdatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "VehicleNo" character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD "VoidReason" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" ALTER COLUMN "Quantity" TYPE numeric(18,3);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" ADD "BelowMinApprovedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" ADD "Discount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" ADD "LineTotal" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" ADD "ReturnedQuantity" numeric(18,3) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "SaleItems" ADD "UnitCost" numeric(18,4) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Roles" ADD "CreatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Roles" ADD "UpdatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ALTER COLUMN "StockQuantity" TYPE numeric(18,3);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ALTER COLUMN "Sku" TYPE character varying(30);
    UPDATE "Products" SET "Sku" = '' WHERE "Sku" IS NULL;
    ALTER TABLE "Products" ALTER COLUMN "Sku" SET NOT NULL;
    ALTER TABLE "Products" ALTER COLUMN "Sku" SET DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "Barcode" character varying(50);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "BrandId" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "CostPrice" numeric(18,4) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "CreatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "Description" character varying(2000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "GaragePrice" numeric(18,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "IsTaxable" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "MinSellingPrice" numeric(18,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "PhotoStorageKey" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "ProductTypeId" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "PurchaseUnitFactor" numeric(18,3);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "PurchaseUnitName" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "QrCode" character varying(16) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "ReorderLevel" numeric(18,3) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "ReorderQuantity" numeric(18,3) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "ShelfLocation" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "Status" character varying(30) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "UnitId" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "UpdatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD "WarrantyMonths" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ALTER COLUMN "Name" TYPE character varying(150);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ALTER COLUMN "Email" TYPE character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Address" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "City" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Code" character varying(20) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "CreatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "CreditAllowed" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "CreditLimit" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "CreditPeriodDays" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "GuarantorName" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "GuarantorPhone" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Mobile" character varying(20) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "NicOrBrn" character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Notes" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Phone2" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "PriceLevel" character varying(30) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Status" character varying(30) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "Type" character varying(30) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Customers" ADD "UpdatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ALTER COLUMN "Name" TYPE character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD "CreatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD "Description" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD "DisplayOrder" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD "IsActive" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD "ParentId" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD "UpdatedById" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "AuditLog" (
        "Id" bigint GENERATED BY DEFAULT AS IDENTITY,
        "UserId" integer,
        "Username" character varying(50),
        "Action" character varying(20) NOT NULL,
        "EntityType" character varying(60) NOT NULL,
        "EntityId" character varying(40),
        "ChangesJson" jsonb,
        "OccurredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_AuditLog" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Brands" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(100) NOT NULL,
        "Kind" character varying(30) NOT NULL,
        "Country" character varying(500),
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_Brands" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "CashSessions" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "UserId" integer NOT NULL,
        "OpenedAt" timestamp with time zone NOT NULL,
        "OpeningCash" numeric(18,2) NOT NULL,
        "ClosedAt" timestamp with time zone,
        "ExpectedCash" numeric(18,2),
        "CountedCash" numeric(18,2),
        "Difference" numeric(18,2),
        "Notes" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_CashSessions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CashSessions_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "CreditSales" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "SaleId" integer NOT NULL,
        "CustomerId" integer NOT NULL,
        "CreditAmount" numeric(18,2) NOT NULL,
        "PaidAmount" numeric(18,2) NOT NULL,
        "ReturnCredit" numeric(18,2) NOT NULL,
        "WrittenOffAmount" numeric(18,2) NOT NULL,
        "Balance" numeric(18,2) NOT NULL,
        "DueDate" date NOT NULL,
        "Status" character varying(30) NOT NULL,
        "PromiseToPayDate" date,
        "WriteOffReason" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_CreditSales" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CreditSales_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_CreditSales_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "CustomerPayments" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ReceiptNo" character varying(30) NOT NULL,
        "CustomerId" integer NOT NULL,
        "PaymentDate" timestamp with time zone NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "UnallocatedAmount" numeric(18,2) NOT NULL,
        "Method" character varying(30) NOT NULL,
        "Reference" character varying(500),
        "ChequeNo" character varying(500),
        "ChequeDate" date,
        "Status" character varying(30) NOT NULL,
        "ReverseReason" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_CustomerPayments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CustomerPayments_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "CustomerVehicles" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "CustomerId" integer NOT NULL,
        "VehicleNo" character varying(20) NOT NULL,
        "Make" character varying(500),
        "Model" character varying(500),
        "Year" integer,
        CONSTRAINT "PK_CustomerVehicles" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CustomerVehicles_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "ExpenseTypes" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(60) NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_ExpenseTypes" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "FollowUpNotes" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "CustomerId" integer NOT NULL,
        "Note" character varying(500) NOT NULL,
        "PromiseDate" date,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_FollowUpNotes" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_FollowUpNotes_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "JobRuns" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(60) NOT NULL,
        "RunKey" character varying(60) NOT NULL,
        "RanAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_JobRuns" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Notifications" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "UserId" integer NOT NULL,
        "Type" character varying(40) NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Body" character varying(2000),
        "Link" character varying(500),
        "IsRead" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Notifications" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Notifications_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "NumberSequences" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(30) NOT NULL,
        "Year" integer NOT NULL,
        "NextValue" bigint NOT NULL,
        CONSTRAINT "PK_NumberSequences" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "PriceHistory" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ProductId" integer NOT NULL,
        "Field" character varying(30) NOT NULL,
        "OldValue" numeric(18,4),
        "NewValue" numeric(18,4),
        "Reason" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_PriceHistory" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PriceHistory_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "ProductPartNumbers" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ProductId" integer NOT NULL,
        "PartNumber" character varying(60) NOT NULL,
        "Kind" character varying(30) NOT NULL,
        CONSTRAINT "PK_ProductPartNumbers" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ProductPartNumbers_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "ProductTypes" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(100) NOT NULL,
        "Description" character varying(500),
        "TracksExpiry" boolean NOT NULL,
        "HasWarranty" boolean NOT NULL,
        "HasVehicleCompatibility" boolean NOT NULL,
        "IsActive" boolean NOT NULL,
        "CategoryId" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_ProductTypes" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ProductTypes_Categories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "RefreshTokens" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "UserId" integer NOT NULL,
        "TokenHash" character varying(100) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        CONSTRAINT "PK_RefreshTokens" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_RefreshTokens_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "ReminderLogs" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "CustomerId" integer NOT NULL,
        "Channel" character varying(30) NOT NULL,
        "Message" character varying(500) NOT NULL,
        "Status" character varying(500) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_ReminderLogs" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ReminderLogs_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "SalePayments" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "SaleId" integer NOT NULL,
        "Method" character varying(30) NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Reference" character varying(500),
        "ChequeNo" character varying(500),
        "ChequeDate" date,
        CONSTRAINT "PK_SalePayments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SalePayments_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "SalesReturns" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ReturnNo" character varying(30) NOT NULL,
        "SaleId" integer NOT NULL,
        "ReturnDate" timestamp with time zone NOT NULL,
        "Reason" character varying(500),
        "Amount" numeric(18,2) NOT NULL,
        "CreditedToAccount" numeric(18,2) NOT NULL,
        "CashRefund" numeric(18,2) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_SalesReturns" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SalesReturns_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Settings" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Key" character varying(60) NOT NULL,
        "Value" jsonb NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Settings" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "StockMovements" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ProductId" integer NOT NULL,
        "Type" character varying(30) NOT NULL,
        "Quantity" numeric(18,3) NOT NULL,
        "UnitCost" numeric(18,4) NOT NULL,
        "BalanceAfter" numeric(18,3) NOT NULL,
        "Reason" character varying(30),
        "ReferenceType" character varying(30),
        "ReferenceId" integer,
        "ReferenceNo" character varying(50),
        "Note" character varying(500),
        "OccurredAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_StockMovements" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_StockMovements_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Suppliers" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(150) NOT NULL,
        "ContactPerson" character varying(500),
        "Phone" character varying(500),
        "Phone2" character varying(500),
        "Email" character varying(500),
        "Address" character varying(500),
        "VatNo" character varying(500),
        "PaymentTermsDays" integer NOT NULL,
        "BankDetails" character varying(500),
        "OurCustomerCode" character varying(500),
        "InvoiceDateFormat" character varying(20) NOT NULL,
        "ChequePayeeName" character varying(500),
        "Notes" character varying(500),
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_Suppliers" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Units" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Name" character varying(50) NOT NULL,
        "Symbol" character varying(10) NOT NULL,
        "AllowsDecimal" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_Units" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Vehicles" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "Make" character varying(60) NOT NULL,
        "Model" character varying(80) NOT NULL,
        "YearFrom" integer,
        "YearTo" integer,
        "EngineCode" character varying(500),
        "FuelType" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_Vehicles" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "WeeklyUnpaidAlerts" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "WeekEnding" date NOT NULL,
        "CustomerCount" integer NOT NULL,
        "TotalOutstanding" numeric(18,2) NOT NULL,
        "TotalOverdue" numeric(18,2) NOT NULL,
        "GeneratedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_WeeklyUnpaidAlerts" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "CashMovements" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "CashSessionId" integer NOT NULL,
        "Type" character varying(30) NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Reason" character varying(500) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_CashMovements" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CashMovements_CashSessions_CashSessionId" FOREIGN KEY ("CashSessionId") REFERENCES "CashSessions" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "PaymentAllocations" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "CustomerPaymentId" integer NOT NULL,
        "CreditSaleId" integer NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        CONSTRAINT "PK_PaymentAllocations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PaymentAllocations_CreditSales_CreditSaleId" FOREIGN KEY ("CreditSaleId") REFERENCES "CreditSales" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_PaymentAllocations_CustomerPayments_CustomerPaymentId" FOREIGN KEY ("CustomerPaymentId") REFERENCES "CustomerPayments" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "Expenses" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ExpenseDate" date NOT NULL,
        "ExpenseTypeId" integer NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Method" character varying(30) NOT NULL,
        "PaidTo" character varying(500),
        "Note" character varying(500),
        "ReceiptStorageKey" character varying(500),
        "CashSessionId" integer,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_Expenses" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Expenses_ExpenseTypes_ExpenseTypeId" FOREIGN KEY ("ExpenseTypeId") REFERENCES "ExpenseTypes" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "AttributeDefinitions" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ProductTypeId" integer NOT NULL,
        "Name" character varying(100) NOT NULL,
        "Code" character varying(60) NOT NULL,
        "DataType" character varying(30) NOT NULL,
        "Unit" character varying(20),
        "Options" text[] NOT NULL,
        "IsRequired" boolean NOT NULL,
        "IsSearchable" boolean NOT NULL,
        "ShowOnQr" boolean NOT NULL,
        "ShowOnLabel" boolean NOT NULL,
        "DisplayOrder" integer NOT NULL,
        "MinValue" numeric(18,4),
        "MaxValue" numeric(18,4),
        "Pattern" character varying(500),
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_AttributeDefinitions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_AttributeDefinitions_ProductTypes_ProductTypeId" FOREIGN KEY ("ProductTypeId") REFERENCES "ProductTypes" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "SalesReturnItems" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "SalesReturnId" integer NOT NULL,
        "SaleItemId" integer NOT NULL,
        "ProductId" integer NOT NULL,
        "Quantity" numeric(18,3) NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Restock" boolean NOT NULL,
        CONSTRAINT "PK_SalesReturnItems" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SalesReturnItems_SalesReturns_SalesReturnId" FOREIGN KEY ("SalesReturnId") REFERENCES "SalesReturns" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "PurchaseInvoices" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "SupplierId" integer NOT NULL,
        "SupplierInvoiceNo" character varying(50) NOT NULL,
        "InvoiceDate" date NOT NULL,
        "SupplyDate" date,
        "DueDate" date,
        "SupplierOrderNo" character varying(500),
        "PlaceOfSupply" character varying(500),
        "DeliveryMode" character varying(500),
        "PaymentType" character varying(30) NOT NULL,
        "Subtotal" numeric(18,2) NOT NULL,
        "TotalLitres" numeric(18,3),
        "Discount" numeric(18,2) NOT NULL,
        "Tax" numeric(18,2) NOT NULL,
        "OtherCharges" numeric(18,2) NOT NULL,
        "GrandTotal" numeric(18,2) NOT NULL,
        "PrintedGrandTotal" numeric(18,2),
        "PaidAmount" numeric(18,2) NOT NULL,
        "Status" character varying(30) NOT NULL,
        "Source" character varying(30) NOT NULL,
        "PostedAt" timestamp with time zone,
        "Notes" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_PurchaseInvoices" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PurchaseInvoices_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "SupplierItemMappings" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "SupplierId" integer NOT NULL,
        "SupplierItemCode" character varying(60),
        "DescriptionKey" character varying(200) NOT NULL,
        "PackUnitCode" character varying(10),
        "ProductId" integer NOT NULL,
        "UnitFactor" numeric(18,3) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_SupplierItemMappings" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SupplierItemMappings_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_SupplierItemMappings_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "SupplierPayments" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "SupplierId" integer NOT NULL,
        "PaymentDate" date NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Method" character varying(30) NOT NULL,
        "ChequeNo" character varying(500),
        "ChequeDate" date,
        "Reference" character varying(500),
        "Note" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_SupplierPayments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SupplierPayments_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "ProductVehicles" (
        "ProductId" integer NOT NULL,
        "VehicleId" integer NOT NULL,
        CONSTRAINT "PK_ProductVehicles" PRIMARY KEY ("ProductId", "VehicleId"),
        CONSTRAINT "FK_ProductVehicles_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ProductVehicles_Vehicles_VehicleId" FOREIGN KEY ("VehicleId") REFERENCES "Vehicles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "WeeklyUnpaidAlertLines" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "AlertId" integer NOT NULL,
        "CustomerId" integer NOT NULL,
        "Outstanding" numeric(18,2) NOT NULL,
        "Overdue" numeric(18,2) NOT NULL,
        "OldestUnpaidDate" date NOT NULL,
        "LastPaymentDate" timestamp with time zone,
        "SellerIds" integer[] NOT NULL,
        CONSTRAINT "PK_WeeklyUnpaidAlertLines" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_WeeklyUnpaidAlertLines_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_WeeklyUnpaidAlertLines_WeeklyUnpaidAlerts_AlertId" FOREIGN KEY ("AlertId") REFERENCES "WeeklyUnpaidAlerts" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "ProductAttributeValues" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "ProductId" integer NOT NULL,
        "AttributeDefinitionId" integer NOT NULL,
        "Value" character varying(500) NOT NULL,
        CONSTRAINT "PK_ProductAttributeValues" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ProductAttributeValues_AttributeDefinitions_AttributeDefini~" FOREIGN KEY ("AttributeDefinitionId") REFERENCES "AttributeDefinitions" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ProductAttributeValues_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "InvoiceDocuments" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "PurchaseInvoiceId" integer,
        "StorageKey" character varying(500) NOT NULL,
        "FileName" character varying(500) NOT NULL,
        "ContentType" character varying(500) NOT NULL,
        "FileHash" character varying(64) NOT NULL,
        "SizeBytes" bigint NOT NULL,
        "OcrStatus" character varying(30) NOT NULL,
        "OcrProvider" character varying(500),
        "OcrResultJson" jsonb,
        "OcrError" character varying(2000),
        "OcrDurationMs" integer,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "CreatedById" integer,
        "UpdatedById" integer,
        CONSTRAINT "PK_InvoiceDocuments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_InvoiceDocuments_PurchaseInvoices_PurchaseInvoiceId" FOREIGN KEY ("PurchaseInvoiceId") REFERENCES "PurchaseInvoices" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE TABLE "PurchaseInvoiceLines" (
        "Id" integer GENERATED BY DEFAULT AS IDENTITY,
        "PurchaseInvoiceId" integer NOT NULL,
        "LineNo" integer NOT NULL,
        "ProductId" integer,
        "SupplierItemCode" character varying(500),
        "SupplierDescription" character varying(500),
        "PackQty" numeric(18,3) NOT NULL,
        "PackUnitCode" character varying(10),
        "Litres" numeric(18,3),
        "UnitFactor" numeric(18,3) NOT NULL,
        "StockQty" numeric(18,3) NOT NULL,
        "RatePerPack" numeric(18,2) NOT NULL,
        "Discount" numeric(18,2) NOT NULL,
        "LineTotal" numeric(18,2) NOT NULL,
        CONSTRAINT "PK_PurchaseInvoiceLines" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PurchaseInvoiceLines_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_PurchaseInvoiceLines_PurchaseInvoices_PurchaseInvoiceId" FOREIGN KEY ("PurchaseInvoiceId") REFERENCES "PurchaseInvoices" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (1, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Rent', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (2, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Electricity', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (3, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Water', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (4, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Telephone/Internet', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (5, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Salaries', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (6, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Transport', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (7, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Repairs', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (8, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Stationery', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (9, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Tea/Meals', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (10, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Bank charges', NULL, NULL);
    INSERT INTO "ExpenseTypes" ("Id", "CreatedAt", "CreatedById", "IsActive", "Name", "UpdatedAt", "UpdatedById")
    VALUES (11, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, TRUE, 'Other', NULL, NULL);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    UPDATE "Roles" SET "CreatedById" = NULL, "UpdatedById" = NULL
    WHERE "Id" = 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    UPDATE "Roles" SET "CreatedById" = NULL, "UpdatedById" = NULL
    WHERE "Id" = 2;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    UPDATE "Roles" SET "CreatedById" = NULL, "UpdatedById" = NULL
    WHERE "Id" = 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (1, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Piece', 'pcs', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (2, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Set', 'set', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (3, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Pair', 'pr', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (4, TRUE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Litre', 'L', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (5, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Can', 'can', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (6, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Bottle', 'btl', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (7, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Drum', 'DR', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (8, TRUE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Kilogram', 'kg', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (9, FALSE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Box', 'box', NULL, NULL);
    INSERT INTO "Units" ("Id", "AllowsDecimal", "CreatedAt", "CreatedById", "Name", "Symbol", "UpdatedAt", "UpdatedById")
    VALUES (10, TRUE, TIMESTAMPTZ '2026-01-01T00:00:00Z', NULL, 'Metre', 'm', NULL, NULL);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Sales_SaleDate" ON "Sales" ("SaleDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Sales_SaleNo" ON "Sales" ("SaleNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Sales_SellerId" ON "Sales" ("SellerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Products_Barcode" ON "Products" ("Barcode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Products_BrandId" ON "Products" ("BrandId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Products_Name" ON "Products" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Products_ProductTypeId" ON "Products" ("ProductTypeId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Products_QrCode" ON "Products" ("QrCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Products_UnitId" ON "Products" ("UnitId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Customers_Code" ON "Customers" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Customers_Mobile" ON "Customers" ("Mobile");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Customers_Name" ON "Customers" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Categories_ParentId_Name" ON "Categories" ("ParentId", "Name") NULLS NOT DISTINCT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_AttributeDefinitions_ProductTypeId_Code" ON "AttributeDefinitions" ("ProductTypeId", "Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_AuditLog_EntityType_EntityId" ON "AuditLog" ("EntityType", "EntityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_AuditLog_OccurredAt" ON "AuditLog" ("OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Brands_Name" ON "Brands" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CashMovements_CashSessionId" ON "CashMovements" ("CashSessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CashSessions_UserId" ON "CashSessions" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CreditSales_CustomerId_Status" ON "CreditSales" ("CustomerId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CreditSales_DueDate" ON "CreditSales" ("DueDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_CreditSales_SaleId" ON "CreditSales" ("SaleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CustomerPayments_CustomerId_PaymentDate" ON "CustomerPayments" ("CustomerId", "PaymentDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_CustomerPayments_ReceiptNo" ON "CustomerPayments" ("ReceiptNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CustomerVehicles_CustomerId" ON "CustomerVehicles" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_CustomerVehicles_VehicleNo" ON "CustomerVehicles" ("VehicleNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Expenses_ExpenseTypeId" ON "Expenses" ("ExpenseTypeId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_ExpenseTypes_Name" ON "ExpenseTypes" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_FollowUpNotes_CustomerId" ON "FollowUpNotes" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_InvoiceDocuments_FileHash" ON "InvoiceDocuments" ("FileHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_InvoiceDocuments_PurchaseInvoiceId" ON "InvoiceDocuments" ("PurchaseInvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_JobRuns_Name_RunKey" ON "JobRuns" ("Name", "RunKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Notifications_UserId_IsRead_CreatedAt" ON "Notifications" ("UserId", "IsRead", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_NumberSequences_Name_Year" ON "NumberSequences" ("Name", "Year");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_PaymentAllocations_CreditSaleId" ON "PaymentAllocations" ("CreditSaleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_PaymentAllocations_CustomerPaymentId" ON "PaymentAllocations" ("CustomerPaymentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_PriceHistory_ProductId" ON "PriceHistory" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_ProductAttributeValues_AttributeDefinitionId" ON "ProductAttributeValues" ("AttributeDefinitionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_ProductAttributeValues_ProductId_AttributeDefinitionId" ON "ProductAttributeValues" ("ProductId", "AttributeDefinitionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_ProductPartNumbers_PartNumber" ON "ProductPartNumbers" ("PartNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_ProductPartNumbers_ProductId" ON "ProductPartNumbers" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_ProductTypes_CategoryId" ON "ProductTypes" ("CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_ProductTypes_Name" ON "ProductTypes" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_ProductVehicles_VehicleId" ON "ProductVehicles" ("VehicleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_PurchaseInvoiceLines_ProductId" ON "PurchaseInvoiceLines" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_PurchaseInvoiceLines_PurchaseInvoiceId" ON "PurchaseInvoiceLines" ("PurchaseInvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_PurchaseInvoices_InvoiceDate" ON "PurchaseInvoices" ("InvoiceDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_PurchaseInvoices_SupplierId_SupplierInvoiceNo" ON "PurchaseInvoices" ("SupplierId", "SupplierInvoiceNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_RefreshTokens_TokenHash" ON "RefreshTokens" ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_RefreshTokens_UserId" ON "RefreshTokens" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_ReminderLogs_CustomerId" ON "ReminderLogs" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SalePayments_SaleId" ON "SalePayments" ("SaleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SalesReturnItems_SalesReturnId" ON "SalesReturnItems" ("SalesReturnId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_SalesReturns_ReturnNo" ON "SalesReturns" ("ReturnNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SalesReturns_SaleId" ON "SalesReturns" ("SaleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Settings_Key" ON "Settings" ("Key");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_StockMovements_ProductId_OccurredAt" ON "StockMovements" ("ProductId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SupplierItemMappings_ProductId" ON "SupplierItemMappings" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SupplierItemMappings_SupplierId_DescriptionKey" ON "SupplierItemMappings" ("SupplierId", "DescriptionKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SupplierItemMappings_SupplierId_SupplierItemCode" ON "SupplierItemMappings" ("SupplierId", "SupplierItemCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_SupplierPayments_SupplierId" ON "SupplierPayments" ("SupplierId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Suppliers_Name" ON "Suppliers" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_Units_Name" ON "Units" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_Vehicles_Make_Model" ON "Vehicles" ("Make", "Model");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_WeeklyUnpaidAlertLines_AlertId" ON "WeeklyUnpaidAlertLines" ("AlertId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE INDEX "IX_WeeklyUnpaidAlertLines_CustomerId" ON "WeeklyUnpaidAlertLines" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    CREATE UNIQUE INDEX "IX_WeeklyUnpaidAlerts_WeekEnding" ON "WeeklyUnpaidAlerts" ("WeekEnding");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Categories" ADD CONSTRAINT "FK_Categories_Categories_ParentId" FOREIGN KEY ("ParentId") REFERENCES "Categories" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_Brands_BrandId" FOREIGN KEY ("BrandId") REFERENCES "Brands" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_Categories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_ProductTypes_ProductTypeId" FOREIGN KEY ("ProductTypeId") REFERENCES "ProductTypes" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_Units_UnitId" FOREIGN KEY ("UnitId") REFERENCES "Units" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD CONSTRAINT "FK_Sales_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    ALTER TABLE "Sales" ADD CONSTRAINT "FK_Sales_Users_SellerId" FOREIGN KEY ("SellerId") REFERENCES "Users" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    PERFORM setval(
        pg_get_serial_sequence('"ExpenseTypes"', 'Id'),
        GREATEST(
            (SELECT MAX("Id") FROM "ExpenseTypes") + 1,
            nextval(pg_get_serial_sequence('"ExpenseTypes"', 'Id'))),
        false);
    PERFORM setval(
        pg_get_serial_sequence('"Units"', 'Id'),
        GREATEST(
            (SELECT MAX("Id") FROM "Units") + 1,
            nextval(pg_get_serial_sequence('"Units"', 'Id'))),
        false);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111021613_FullShopSystem') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261111021613_FullShopSystem', '10.0.14');
    END IF;
END $EF$;
COMMIT;

