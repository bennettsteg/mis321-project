-- Storefront chat's read-only MySQL account (issue #42, part of #34). It only runs AI-authored SELECTs for Guest and
-- Customer chat, and is granted SELECT on exactly the tables those tools read:
--   Products, Categories   -> Products tool
--   Orders, OrderItems     -> Orders tool (Guest code lookup + Customer-scoped)
--   PolicyDocuments        -> Policy tool
-- No access to Customers or Staff, and no write privilege (INSERT/UPDATE/DELETE/DDL). The code-layer validator
-- (issue #36) is the first defense against non-SELECTs; this account is the second, so even a validator bug cannot
-- write or read outside this list.
--
-- Safe to re-run. Run again whenever a new Storefront tool table is added here.
--
-- Database name: assumes `craftstore` (README.md "One-Time Setup"). For another database (e.g. a disposable test
-- one), replace `craftstore.` below first.
--
-- Password: a LOCAL DEV credential, committed deliberately like the repo's other dev credentials. Never reuse it, or
-- this script unmodified, outside a disposable local/dev MySQL instance.

CREATE USER IF NOT EXISTS 'craftstore_storefront_ro'@'%' IDENTIFIED BY 'storefront_ro_devpass';

GRANT SELECT ON craftstore.Products TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.Categories TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.Orders TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.OrderItems TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.PolicyDocuments TO 'craftstore_storefront_ro'@'%';

FLUSH PRIVILEGES;
