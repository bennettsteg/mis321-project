import test from "node:test";
import assert from "node:assert/strict";
import { screensFor, resolveScreen } from "../../src/CraftStore.Web/AdminApp/js/screens.js";

const ids = (role) => screensFor(role).map((screen) => screen.id);

test("a Cashier sees POS and Users", () => {
  assert.deepEqual(ids("Cashier"), ["pos", "users"]);
});

test("a Manager sees POS, Reporting, Products and Users", () => {
  assert.deepEqual(ids("Manager"), ["pos", "reporting", "products", "users"]);
});

test("the Inventory placeholder is gone", () => {
  assert.ok(!ids("Manager").includes("inventory"));
  assert.equal(resolveScreen("#/inventory", "Manager").id, "pos");
});

test("a Cashier who forces the Reporting or Products URL falls back to a permitted screen", () => {
  for (const hash of ["#/reporting", "#/products"]) {
    assert.equal(resolveScreen(hash, "Cashier").id, "pos");
  }
});

test("a Manager can open every screen by hash", () => {
  for (const id of ids("Manager")) {
    assert.equal(resolveScreen(`#/${id}`, "Manager").id, id);
  }
});
