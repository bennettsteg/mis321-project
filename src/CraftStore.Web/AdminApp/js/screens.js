// The Staff Portal screens and who may see them, in navigation order. Users (users.js) and Products (products.js)
// are built; POS and Reporting are still placeholders.
//
// `roles` only decides what the shell shows. It is not security: every /api/admin/* endpoint enforces its own
// policy (ManagerOnly for Reporting and Products data), so a Cashier who forces the URL still gets nothing from the API.
//
// Each screen follows the same shape: it keeps one stored copy of its data (`initialData`), and `render` is a pure
// function of that data that only writes to the DOM node it is given. A screen may also have `load` (fetch its data when
// shown) and `actions` (event handlers by name); app.js documents how both are called.

import { productsScreen } from "./products.js";
import { usersScreen } from "./users.js";

export const SCREENS = [
  {
    id: "pos",
    title: "Point of Sale",
    roles: ["Cashier", "Manager"],
    initialData: () => ({}),
    render(container) {
      container.replaceChildren(
        heading("Point of Sale"),
        paragraph("In-person sales and manual tender entry will live here.")
      );
    }
  },
  {
    id: "reporting",
    title: "Reporting",
    roles: ["Manager"],
    initialData: () => ({}),
    render(container) {
      container.replaceChildren(
        heading("Reporting"),
        paragraph("Inventory and sales reporting will live here.")
      );
    }
  },
  productsScreen,
  usersScreen
];

export const DEFAULT_SCREEN_ID = "pos";

function heading(text) {
  const el = document.createElement("h1");
  el.textContent = text;
  return el;
}

function paragraph(text) {
  const el = document.createElement("p");
  el.textContent = text;
  return el;
}

/** The screens a Role may see, in navigation order. */
export function screensFor(role) {
  return SCREENS.filter((screen) => screen.roles.includes(role));
}

/**
 * Maps a location hash ("#/reporting") to a screen the Role may see. Unknown routes and screens the Role cannot see
 * fall back to the default screen.
 */
export function resolveScreen(hash, role) {
  const id = (hash || "").replace(/^#\/?/, "");
  const visible = screensFor(role);
  return visible.find((screen) => screen.id === id) ?? visible.find((screen) => screen.id === DEFAULT_SCREEN_ID) ?? visible[0];
}
