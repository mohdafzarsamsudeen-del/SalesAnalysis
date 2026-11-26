-- ============================================================================
-- SALES ANALYSIS STORED PROCEDURES (MariaDB / MySQL)
-- ============================================================================

USE sales_analysis;

DELIMITER $$

-- Data Refresh Logs

DROP PROCEDURE IF EXISTS sp_DataRefresh_Start$$
CREATE PROCEDURE sp_DataRefresh_Start(
    IN p_SourceFile VARCHAR(500)
)
BEGIN
    INSERT INTO DataRefreshLogs (StartedAt, Status, SourceFile)
    VALUES (UTC_TIMESTAMP(), 'Running', p_SourceFile);

    SELECT Id, StartedAt, FinishedAt, Status, RowsLoaded, RowsFailed, ErrorMessage, SourceFile
    FROM DataRefreshLogs
    WHERE Id = LAST_INSERT_ID();
END$$

DROP PROCEDURE IF EXISTS sp_DataRefresh_Finish$$
CREATE PROCEDURE sp_DataRefresh_Finish(
    IN p_Id           INT,
    IN p_Status       VARCHAR(30),
    IN p_RowsLoaded   INT,
    IN p_RowsFailed   INT,
    IN p_ErrorMessage TEXT
)
BEGIN
    UPDATE DataRefreshLogs
    SET FinishedAt   = UTC_TIMESTAMP(),
        Status       = p_Status,
        RowsLoaded   = p_RowsLoaded,
        RowsFailed   = p_RowsFailed,
        ErrorMessage = p_ErrorMessage
    WHERE Id = p_Id;

    SELECT Id, StartedAt, FinishedAt, Status, RowsLoaded, RowsFailed, ErrorMessage, SourceFile
    FROM DataRefreshLogs
    WHERE Id = p_Id;
END$$

-- Revenue Analysis

DROP PROCEDURE IF EXISTS sp_Revenue_Total$$
CREATE PROCEDURE sp_Revenue_Total(
    IN p_From DATE,
    IN p_To   DATE
)
BEGIN
    SELECT ROUND(COALESCE(SUM(QuantitySold * UnitPrice * (1 - Discount)), 0), 2) AS TotalRevenue
    FROM Orders
    WHERE DateOfSale BETWEEN p_From AND p_To;
END$$

DROP PROCEDURE IF EXISTS sp_Revenue_ByProduct$$
CREATE PROCEDURE sp_Revenue_ByProduct(
    IN p_From DATE,
    IN p_To   DATE
)
BEGIN
    SELECT p.ExternalId AS ProductId,
           p.Name       AS ProductName,
           ROUND(SUM(o.QuantitySold * o.UnitPrice * (1 - o.Discount)), 2) AS Revenue
    FROM Orders o
    INNER JOIN Products p ON o.ProductId = p.Id
    WHERE o.DateOfSale BETWEEN p_From AND p_To
    GROUP BY p.Id, p.ExternalId, p.Name
    ORDER BY Revenue DESC;
END$$

DROP PROCEDURE IF EXISTS sp_Revenue_ByCategory$$
CREATE PROCEDURE sp_Revenue_ByCategory(
    IN p_From DATE,
    IN p_To   DATE
)
BEGIN
    SELECT c.Name AS Category,
           ROUND(SUM(o.QuantitySold * o.UnitPrice * (1 - o.Discount)), 2) AS Revenue
    FROM Orders o
    INNER JOIN Products p   ON o.ProductId = p.Id
    INNER JOIN Categories c ON p.CategoryId = c.Id
    WHERE o.DateOfSale BETWEEN p_From AND p_To
    GROUP BY c.Id, c.Name
    ORDER BY Revenue DESC;
END$$

DROP PROCEDURE IF EXISTS sp_Revenue_ByRegion$$
CREATE PROCEDURE sp_Revenue_ByRegion(
    IN p_From DATE,
    IN p_To   DATE
)
BEGIN
    SELECT r.Name AS Region,
           ROUND(SUM(o.QuantitySold * o.UnitPrice * (1 - o.Discount)), 2) AS Revenue
    FROM Orders o
    INNER JOIN Regions r ON o.RegionId = r.Id
    WHERE o.DateOfSale BETWEEN p_From AND p_To
    GROUP BY r.Id, r.Name
    ORDER BY Revenue DESC;
END$$

DROP PROCEDURE IF EXISTS sp_Revenue_Trend$$
CREATE PROCEDURE sp_Revenue_Trend(
    IN p_From        DATE,
    IN p_To          DATE,
    IN p_Granularity VARCHAR(20)
)
BEGIN
    DECLARE v_Granularity VARCHAR(20);
    SET v_Granularity = LOWER(p_Granularity);

    IF v_Granularity = 'monthly' THEN
        SELECT YEAR(DateOfSale)  AS Year,
               MONTH(DateOfSale) AS Month,
               CAST(NULL AS SIGNED) AS Quarter,
               ROUND(SUM(QuantitySold * UnitPrice * (1 - Discount)), 2) AS Revenue
        FROM Orders
        WHERE DateOfSale BETWEEN p_From AND p_To
        GROUP BY YEAR(DateOfSale), MONTH(DateOfSale)
        ORDER BY Year, Month;
    ELSEIF v_Granularity = 'quarterly' THEN
        SELECT YEAR(DateOfSale)    AS Year,
               CAST(NULL AS SIGNED) AS Month,
               QUARTER(DateOfSale) AS Quarter,
               ROUND(SUM(QuantitySold * UnitPrice * (1 - Discount)), 2) AS Revenue
        FROM Orders
        WHERE DateOfSale BETWEEN p_From AND p_To
        GROUP BY YEAR(DateOfSale), QUARTER(DateOfSale)
        ORDER BY Year, Quarter;
    ELSEIF v_Granularity = 'yearly' THEN
        SELECT YEAR(DateOfSale)    AS Year,
               CAST(NULL AS SIGNED) AS Month,
               CAST(NULL AS SIGNED) AS Quarter,
               ROUND(SUM(QuantitySold * UnitPrice * (1 - Discount)), 2) AS Revenue
        FROM Orders
        WHERE DateOfSale BETWEEN p_From AND p_To
        GROUP BY YEAR(DateOfSale)
        ORDER BY Year;
    ELSE
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'Invalid granularity. Use monthly, quarterly, or yearly.';
    END IF;
END$$

DELIMITER ;
