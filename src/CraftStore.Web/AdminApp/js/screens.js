// Staff Portal screens and who may see them, in nav order. Reporting, Products and Users are built; POS is a
// placeholder.
//
// `roles` only controls what the shell shows, not security: every /api/admin/* endpoint enforces its own policy, so
// a Cashier forcing the URL gets nothing.
//
// Each screen keeps one copy of its data (`initialData`) and a pure `render` that only writes to the given DOM node.
// It may also have `load` and `actions` (see app.js).

import { productsScreen } from "./products.js";
import { reportingScreen } from "./reporting.js";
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
  reportingScreen,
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

/** Maps a hash ("#/reporting") to a screen the Role may see, else the default screen. */
export function resolveScreen(hash, role) {
  const id = (hash || "").replace(/^#\/?/, "");
  const visible = screensFor(role);
  return visible.find((screen) => screen.id === id) ?? visible.find((screen) => screen.id === DEFAULT_SCREEN_ID) ?? visible[0];
}
