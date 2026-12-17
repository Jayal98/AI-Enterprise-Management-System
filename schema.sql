CREATE TABLE Orders (
  Id INT IDENTITY(1001,1) PRIMARY KEY,
  Customer NVARCHAR(120) NOT NULL,
  Amount DECIMAL(12,2) NOT NULL CHECK (Amount > 0),
  Status NVARCHAR(20) NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending','Approved','Rejected')),
  CreatedUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Orders_Status ON Orders(Status);
CREATE TABLE OrderAudit (
  Id INT IDENTITY PRIMARY KEY,
  OrderId INT NOT NULL REFERENCES Orders(Id),
  Decision NVARCHAR(20) NOT NULL CHECK (Decision IN ('Approved','Rejected')),
  Actor NVARCHAR(120) NOT NULL,
  CreatedUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
INSERT INTO Orders(Customer,Amount,Status) VALUES
('Northwind Demo',1250.00,'Pending'),('Harbor Demo',340.25,'Approved'),('Summit Demo',780.00,'Pending');
