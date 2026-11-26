-- ============================================================================
-- SALES ANALYSIS DATABASE SCHEMA (MariaDB / MySQL)
-- Normalized 3NF schema for historical sales data
-- ============================================================================

CREATE DATABASE IF NOT EXISTS sales_analysis
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE sales_analysis;

-- 1. CATEGORIES
CREATE TABLE IF NOT EXISTS Categories (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    Name      VARCHAR(200) NOT NULL,
    CreatedAt DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_categories_name (Name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 2. REGIONS
CREATE TABLE IF NOT EXISTS Regions (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    Name      VARCHAR(200) NOT NULL,
    CreatedAt DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_regions_name (Name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 3. PAYMENT METHODS
CREATE TABLE IF NOT EXISTS PaymentMethods (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    Name      VARCHAR(100) NOT NULL,
    CreatedAt DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_paymentmethods_name (Name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 4. CUSTOMERS
CREATE TABLE IF NOT EXISTS Customers (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    ExternalId VARCHAR(100) NOT NULL,
    Name       VARCHAR(250) NOT NULL,
    Email      VARCHAR(320) NOT NULL,
    Address    VARCHAR(500) NOT NULL,
    CreatedAt  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uq_customers_externalid (ExternalId),
    INDEX idx_customers_email (Email)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 5. PRODUCTS
CREATE TABLE IF NOT EXISTS Products (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    ExternalId VARCHAR(100) NOT NULL,
    Name       VARCHAR(500) NOT NULL,
    CategoryId INT          NOT NULL,
    CreatedAt  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uq_products_externalid (ExternalId),
    INDEX idx_products_categoryid (CategoryId),
    CONSTRAINT fk_products_category FOREIGN KEY (CategoryId) REFERENCES Categories(Id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 6. ORDERS
CREATE TABLE IF NOT EXISTS Orders (
    Id              BIGINT AUTO_INCREMENT PRIMARY KEY,
    ExternalOrderId BIGINT         NOT NULL,
    ProductId       INT            NOT NULL,
    CustomerId      INT            NOT NULL,
    RegionId        INT            NOT NULL,
    PaymentMethodId INT            NOT NULL,
    DateOfSale      DATE           NOT NULL,
    QuantitySold    INT            NOT NULL,
    UnitPrice       DECIMAL(18,4)  NOT NULL,
    Discount        DECIMAL(5,4)   NOT NULL DEFAULT 0.0000,
    ShippingCost    DECIMAL(18,4)  NOT NULL DEFAULT 0.0000,
    CreatedAt       DATETIME       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_orders_externalorderid (ExternalOrderId),
    INDEX idx_orders_dateofsale (DateOfSale),
    INDEX idx_orders_product_date (ProductId, DateOfSale),
    INDEX idx_orders_region_date (RegionId, DateOfSale),
    CONSTRAINT fk_orders_product       FOREIGN KEY (ProductId)       REFERENCES Products(Id)       ON DELETE RESTRICT,
    CONSTRAINT fk_orders_customer      FOREIGN KEY (CustomerId)      REFERENCES Customers(Id)      ON DELETE RESTRICT,
    CONSTRAINT fk_orders_region        FOREIGN KEY (RegionId)        REFERENCES Regions(Id)        ON DELETE RESTRICT,
    CONSTRAINT fk_orders_paymentmethod FOREIGN KEY (PaymentMethodId) REFERENCES PaymentMethods(Id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 7. DATA REFRESH LOGS
CREATE TABLE IF NOT EXISTS DataRefreshLogs (
    Id           INT AUTO_INCREMENT PRIMARY KEY,
    StartedAt    DATETIME     NOT NULL,
    FinishedAt   DATETIME     NULL,
    Status       VARCHAR(30)  NOT NULL DEFAULT 'Running',
    RowsLoaded   INT          NULL,
    RowsFailed   INT          NULL,
    ErrorMessage TEXT         NULL,
    SourceFile   VARCHAR(500) NOT NULL,
    INDEX idx_datarefreshlogs_startedat (StartedAt)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
