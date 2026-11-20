-- Staff-Portal-context read-only MySQL account for the AI Chat Assistant (issue #42, part of
-- #34's SQL-authoring redesign).
--
-- This account is used only to execute AI-authored SELECTs for the Staff Portal chat endpoint
-- (Cashier and Manager identity tiers). It is granted SELECT only, on exactly the tables the
-- Staff-Portal-context tools read today - the same table list as the Storefront account, because
-- the Inventory tool reads only Products/Categories (no new tables beyond what Products/Orders/
-- Policy already need):
--
--   Products, Categories   -> Products tool, Inventory tool (Manager-only)
--   Orders, OrderItems     -> Orders tool
--   PolicyDocuments        -> Policy tool
--
-- IMPORTANT: even though this is the more-privileged of the two accounts (it will back more
-- tools as the Staff Portal grows), it deliberately does NOT get SELECT on Customers or Staff.
-- No tool built so far needs either table; granting them "just in case" would mean an AI-authored
-- query could read customer PII or staff credentials the moment a validator bug let an
-- unexpected SELECT through. When a future tool genuinely needs one of those tables, add that
-- single GRANT in a new, reviewable script - don't widen this one silently.
--
-- No write privilege of any kind (INSERT/UPDATE/DELETE/DDL) is granted either, for the same
-- defense-in-depth reason described in 001-create-storefront-readonly-account.sql.
--
-- Idempotent / safe to re-run: CREATE USER IF NOT EXISTS skips if the account already exists,
-- and re-granting an already-held privilege is a no-op.
--
-- Database name: this script assumes the database is named `craftstore` (see
-- 001-create-storefront-readonly-account.sql for the same note on test databases).
--
-- Password: the placeholder below is a LOCAL DEV credential only - see
-- 001-create-storefront-readonly-account.sql for why this is committed and when it's safe to use
-- as-is.

CREATE USER IF NOT EXISTS 'craftstore_staffportal_ro'@'%' IDENTIFIED BY 'staffportal_ro_devpass';

GRANT SELECT ON craftstore.Products TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.Categories TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.Orders TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.OrderItems TO 'craftstore_staffportal_ro'@'%';
GRANT SELECT ON craftstore.PolicyDocuments TO 'craftstore_staffportal_ro'@'%';

-- Explicitly NOT granted, by design - see the comment above: Customers, Staff.

FLUSH PRIVILEGES;
