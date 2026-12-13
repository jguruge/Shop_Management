-- Apply once to the ShopManagement SQL Server database before starting the updated API.
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Suppliers (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
        Name nvarchar(200) NOT NULL,
        Phone nvarchar(50) NULL,
        Email nvarchar(254) NULL,
        Address nvarchar(500) NULL,
        CreatedAt datetime2 NOT NULL,
        UpdatedAt datetime2 NULL
    );
END;

IF COL_LENGTH(N'dbo.Products', N'Description') IS NULL
    ALTER TABLE dbo.Products ADD Description nvarchar(2000) NULL;
IF COL_LENGTH(N'dbo.Products', N'CostPrice') IS NULL
    ALTER TABLE dbo.Products ADD CostPrice decimal(18,2) NOT NULL CONSTRAINT DF_Products_CostPrice DEFAULT (0);
IF COL_LENGTH(N'dbo.Products', N'MinimumPrice') IS NULL
    ALTER TABLE dbo.Products ADD MinimumPrice decimal(18,2) NOT NULL CONSTRAINT DF_Products_MinimumPrice DEFAULT (0);
IF COL_LENGTH(N'dbo.Products', N'MaximumPrice') IS NULL
    ALTER TABLE dbo.Products ADD MaximumPrice decimal(18,2) NOT NULL CONSTRAINT DF_Products_MaximumPrice DEFAULT (0);
IF COL_LENGTH(N'dbo.Products', N'SupplierId') IS NULL
    ALTER TABLE dbo.Products ADD SupplierId int NULL;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Products_Suppliers_SupplierId')
    ALTER TABLE dbo.Products ADD CONSTRAINT FK_Products_Suppliers_SupplierId
        FOREIGN KEY (SupplierId) REFERENCES dbo.Suppliers(Id) ON DELETE SET NULL;

IF NOT EXISTS (SELECT 1 FROM dbo.Suppliers WHERE Name = N'Geethanie Motor Stores (Pvt) Ltd')
BEGIN
    INSERT INTO dbo.Suppliers (Name, Phone, Email, Address, CreatedAt)
    VALUES (N'Geethanie Motor Stores (Pvt) Ltd', N'071 689 6053', N'geethaniem@sltnet.lk',
        N'179A-181, Panchikawatta Road, Colombo 10, Sri Lanka', SYSUTCDATETIME());
END;
