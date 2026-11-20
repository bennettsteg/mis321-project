-- Storefront-context read-only MySQL account for the AI Chat Assistant (issue #42, part of #34's
-- SQL-authoring redesign).
--
-- This account is used only to execute AI-authored SELECTs for the Storefront chat endpoint
-- (Guest and signed-in-Customer identity tiers). It is granted SELECT only, on exactly the
-- tables the Storefront-context tools read today:
--
--   Products, Categories   -> Products tool
--   Orders, OrderItems     -> Orders tool (Guest confirmation-code lookup + Customer-scoped)
--   PolicyDocuments        -> Policy tool
--
-- It deliberately has no access to Customers or Staff (no Storefront-context tool reads either
-- table) and no write privilege of any kind (INSERT/UPDATE/DELETE/DDL) - a code-layer validator
-- (issue #36) is the first line of defense against anything but a SELECT reaching the database,
-- and this account is the second: even a validator bug cannot turn into a write, or a read of a
-- table outside this list, because the database connection itself cannot do those things.
--
-- Idempotent / safe to re-run: CREATE USER IF NOT EXISTS skips if the account already exists,
-- and re-granting an already-held privilege is a no-op. Run this again any time the Storefront
-- tool set changes and needs a new table added here.
--
-- Database name: this script assumes the database is named `craftstore`, matching this repo's
-- documented local/dev setup (see README.md "One-Time Setup"). If you run it against a
-- differently-named database (e.g. a disposable test database), replace `craftstore.` below
-- with that database's name first.
--
-- Password: the placeholder below is a LOCAL DEV credential only, committed deliberately -
-- consistent with this repo's existing convention of checking in non-production dev credentials
-- (see README's MYSQL_ROOT_PASSWORD and dev Staff seed accounts). Do not reuse this password, or
-- this script unmodified, against anything but a disposable local/dev MySQL instance.

CREATE USER IF NOT EXISTS 'craftstore_storefront_ro'@'%' IDENTIFIED BY 'storefront_ro_devpass';

GRANT SELECT ON craftstore.Products TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.Categories TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.Orders TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.OrderItems TO 'craftstore_storefront_ro'@'%';
GRANT SELECT ON craftstore.PolicyDocuments TO 'craftstore_storefront_ro'@'%';

FLUSH PRIVILEGES;
