-- Staff Portal chat's read-only MySQL account (issue #42, part of #34). It only runs AI-authored SELECTs for Cashier
-- and Manager chat, and is granted SELECT on exactly the tables those tools read (the same list as the Storefront
-- account, since Inventory only needs Products/Categories):
--   Products, Categories   -> Products tool, Inventory tool (Manager-only)
--   Orders, OrderItems     -> Orders tool
--   PolicyDocuments        -> Policy tool
-- IMPORTANT: although the more privileged account, it deliberately has NO SELECT on Customers or Staff. No tool
-- needs them, and granting "just in case" would let a validator bug expose customer PII or staff credentials. When a
-- tool needs one, add that single GRANT in a new, reviewable script rather than widening this one.
--
-- No write privilege (INSERT/UPDATE/DELETE/DDL), for the same defense-in-depth reason as
-- 001-create-storefront-readonly-account.sql.
--
-- Safe to re-run. See 001 for notes on the `craftstore` database name and the committed LOCAL DEV password.

CREATE USER IF NOT EXISTS 'craftstore_staffportal_ro'@'%' IDENTIFIED BY 'staffportal_ro_devpass';

GRANT SELECT ON craftstore.Products TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.Categories TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.Orders TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.OrderItems TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.PolicyDocuments TO 'craftstore_staffportal_ro'@'%';

-- Explicitly NOT granted, by design - see the comment above: Customers, Staff.

FLUSH PRIVILEGES;
