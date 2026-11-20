// Staff Portal shell: one stored copy of state, one refresh() that re-renders from it.
//
//   state.status      "loading" | "ready" | "error"
//   state.me          { email, role } of the signed-in Staff member (from /api/admin/me)
//   state.screen      the active screen definition, derived from the location hash and the Role
//   state.screenData  { [screenId]: that screen's single stored copy of its data }
//
// Event handlers change state and call refresh(); render functions never do either. The chat widget is mounted by
// its own script outside #app, so re-rendering never touches it.

import * as api from "./api.js";
import { renderApp } from "./render.js";
import { SCREENS, resolveScreen } from "./screens.js";

const root = document.getElementById("app");

const state = {
  status: "loading",
  me: null,
  screen: null,
  screenData: Object.fromEntries(SCREENS.map((screen) => [screen.id, screen.initialData()]))
};

function refresh() {
  renderApp(root, state);
}

function syncRoute() {
  state.screen = resolveScreen(window.location.hash, state.me.role);
  // Keep the address bar honest when the requested screen was not available to this Role.
  if (window.location.hash !== `#/${state.screen.id}`) {
    window.history.replaceState(null, "", `#/${state.screen.id}`);
  }
}

async function start() {
  refresh();
  try {
    state.me = await api.getMe();
    syncRoute();
    state.status = "ready";
  } catch (err) {
    state.status = "error";
    state.error = "The Staff Portal could not be loaded. Try reloading the page.";
    console.error(err);
  }
  refresh();
}

window.addEventListener("hashchange", () => {
  if (state.status !== "ready") return;
  syncRoute();
  refresh();
});

// Form submits go to the active screen's `actions[form.dataset.action]` with that screen's stored data.
root.addEventListener("submit", async (event) => {
  const form = event.target.closest("form[data-action]");
  const handler = form && state.screen?.actions?.[form.dataset.action];
  if (!handler) return;
  event.preventDefault();
  try {
    await handler({ data: state.screenData[state.screen.id], form, api, refresh });
  } catch (err) {
    console.error(err);
  }
});

root.addEventListener("click", async (event) => {
  if (!event.target.closest("[data-action='logout']")) return;
  try {
    await api.logout();
  } catch (err) {
    console.error(err);
  }
  window.location.assign(api.LOGIN_URL);
});

start();
