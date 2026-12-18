-- B2B Siparis, Stok ve Cari Ornek Veritabani Semasi (MS SQL Server)
-- Hafta 1: Salt-okunur MCP araclari icin ornek tablolar ve veriler

CREATE TABLE Customers (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    CustomerCode NVARCHAR(20) NOT NULL UNIQUE,
    CompanyName NVARCHAR(150) NOT NULL,
    Tier NVARCHAR(20) NOT NULL -- 'Gold', 'Silver', 'Standard'
);

CREATE TABLE Products (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Sku NVARCHAR(30) NOT NULL UNIQUE,
    ProductName NVARCHAR(150) NOT NULL,
    StockQuantity INT NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL
);

CREATE TABLE Orders (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES Customers(Id),
    OrderDate DATETIME2 NOT NULL,
    TotalAmount DECIMAL(18,2) NOT NULL,
    Status NVARCHAR(30) NOT NULL -- 'Completed', 'Shipped', 'Pending'
);

CREATE TABLE Invoices (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL REFERENCES Orders(Id),
    DueDate DATETIME2 NOT NULL,
    Paid BIT NOT NULL DEFAULT 0,
    Amount DECIMAL(18,2) NOT NULL
);

INSERT INTO Customers (CustomerCode, CompanyName, Tier) VALUES
('CUST-001', N'ABC Lojistik A.S.', 'Gold'),
('CUST-002', N'Marmara Toptan Ltd.', 'Silver'),
('CUST-003', N'Anadolu Uretim San.', 'Standard');

INSERT INTO Products (Sku, ProductName, StockQuantity, UnitPrice) VALUES
('SKU-101', N'Endustriyel Barkod Okuyucu X2', 4, 3450.00),
('SKU-102', N'Termal Etiket Yazici Pro', 18, 6200.00),
('SKU-103', N'Depo El Terminali Z9', 2, 14800.00);

INSERT INTO Orders (CustomerId, OrderDate, TotalAmount, Status) VALUES
(1, DATEADD(DAY, -12, GETUTCDATE()), 17250.00, 'Completed'),
(2, DATEADD(DAY, -42, GETUTCDATE()), 12400.00, 'Completed'),
(3, DATEADD(DAY, -5, GETUTCDATE()), 29600.00, 'Shipped');

INSERT INTO Invoices (OrderId, DueDate, Paid, Amount) VALUES
(1, DATEADD(DAY, 18, GETUTCDATE()), 0, 17250.00),
(2, DATEADD(DAY, -15, GETUTCDATE()), 0, 12400.00),
(3, DATEADD(DAY, 25, GETUTCDATE()), 1, 29600.00);
