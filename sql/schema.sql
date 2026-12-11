CREATE DATABASE ProductCatalog;
GO

USE ProductCatalog;
GO

CREATE TABLE dbo.Products
(
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    Sku           nvarchar(50) NOT NULL,
    Name          nvarchar(200) NOT NULL,
    Description   nvarchar(2000) NULL,
    Price         decimal(18,2) NOT NULL,
    StockQuantity int NOT NULL CONSTRAINT DF_Products_StockQuantity DEFAULT (0),
    CreatedUtc    datetime2(3) NOT NULL CONSTRAINT DF_Products_CreatedUtc DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Products_Sku UNIQUE (Sku),
    CONSTRAINT CK_Products_Price CHECK (Price > 0),
    CONSTRAINT CK_Products_StockQuantity CHECK (StockQuantity >= 0)
);
GO

CREATE TABLE dbo.InventoryMovements
(
    Id             bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_InventoryMovements PRIMARY KEY,
    ProductId      int NOT NULL,
    QuantityChange int NOT NULL,
    Reason         nvarchar(250) NOT NULL,
    CreatedUtc     datetime2(3) NOT NULL CONSTRAINT DF_InventoryMovements_CreatedUtc DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT FK_InventoryMovements_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(Id) ON DELETE CASCADE
);
GO

CREATE INDEX IX_Products_Name ON dbo.Products(Name, Id);
CREATE INDEX IX_InventoryMovements_ProductId_CreatedUtc ON dbo.InventoryMovements(ProductId, CreatedUtc DESC);
GO

INSERT INTO dbo.Products (Sku, Name, Description, Price, StockQuantity)
VALUES
    (N'CAM-001', N'Compact Camera', N'Example catalog row', 249.99, 12),
    (N'MIC-002', N'USB Microphone', N'Example catalog row', 79.50, 30),
    (N'LED-003', N'LED Panel Light', N'Example catalog row', 119.00, 8);
GO
