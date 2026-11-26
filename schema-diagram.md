# Sales Analysis Database Schema

Normalized 3NF MariaDB schema. `Orders` is the central fact table, while `Categories`, `Regions`, `PaymentMethods`, `Customers`, and `Products` store deduplicated reference data.

## Entity-Relationship Diagram

```mermaid
erDiagram
    CATEGORIES {
        int Id PK
        string Name UK
    }
    REGIONS {
        int Id PK
        string Name UK
    }
    PAYMENT_METHODS {
        int Id PK
        string Name UK
    }
    CUSTOMERS {
        int Id PK
        string ExternalId UK
        string Name
        string Email
        string Address
    }
    PRODUCTS {
        int Id PK
        string ExternalId UK
        string Name
        int CategoryId FK
    }
    ORDERS {
        bigint Id PK
        bigint ExternalOrderId UK
        int ProductId FK
        int CustomerId FK
        int RegionId FK
        int PaymentMethodId FK
        date DateOfSale IDX
        int QuantitySold
        decimal UnitPrice
        decimal Discount
        decimal ShippingCost
    }
    DATA_REFRESH_LOGS {
        int Id PK
        datetime StartedAt IDX
        datetime FinishedAt
        string Status
        int RowsLoaded
        int RowsFailed
        string ErrorMessage
        string SourceFile
    }

    CATEGORIES ||--o{ PRODUCTS : "has"
    PRODUCTS    ||--o{ ORDERS   : "sold in"
    CUSTOMERS   ||--o{ ORDERS   : "places"
    REGIONS     ||--o{ ORDERS   : "ships to"
    PAYMENT_METHODS ||--o{ ORDERS : "paid by"
```

## Table Summary

| Table | Purpose |
|---|---|
| `Orders` | Core fact table storing one row per order line |
| `Products` | Deduplicated product catalogue linked to `Categories` |
| `Customers` | Deduplicated customer records |
| `Categories` | Product categories (`Electronics`, `Shoes`, `Clothing`, etc.) |
| `Regions` | Sales regions (`North America`, `Europe`, `Asia`, etc.) |
| `PaymentMethods` | Payment methods (`Credit Card`, `PayPal`, `Debit Card`, etc.) |
| `DataRefreshLogs` | Audit trail for every scheduled or manual CSV refresh |

## Key Indexes

| Table | Column(s) | Type | Purpose |
|---|---|---|---|
| `Orders` | `ExternalOrderId` | UNIQUE | Duplicate prevention on append imports |
| `Orders` | `DateOfSale` | INDEX | Fast date-range filtering |
| `Orders` | `ProductId, DateOfSale` | INDEX | Product revenue queries |
| `Orders` | `RegionId, DateOfSale` | INDEX | Region revenue queries |
| `Products` | `ExternalId` | UNIQUE | Lookup cache deduplication |
| `Customers` | `ExternalId` | UNIQUE | Lookup cache deduplication |
| `Categories` | `Name` | UNIQUE | Lookup cache deduplication |
| `Regions` | `Name` | UNIQUE | Lookup cache deduplication |
| `PaymentMethods` | `Name` | UNIQUE | Lookup cache deduplication |
| `DataRefreshLogs` | `StartedAt` | INDEX | Ordering refresh history |
