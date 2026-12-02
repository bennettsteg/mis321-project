// Staff Portal shell: one copy of state, one refresh() that re-renders from it.
//   state.status      "loading" | "ready" | "error"
//   state.me          { email, role } of the signed-in Staff member (/api/admin/me)
//   state.screen      active screen definition, from the location hash and Role
//   state.screenData  { [screenId]: that screen's data }
// Event handlers change state and call refresh(); render functions do neither. The chat widget is mounted outside
// #app, so re-rendering never touches it.
//
// Optional screen hooks (see screens.js):
//   load(ctx)              screen shown; fetch into its data and call refresh()
//   leave(data)            another screen shown; stop timers (e.g. Reporting's polling)
//   actions[name](ctx)     submitted form[data-action=name], clicked non-submit button[data-action=name], or
//     input/change on [data-input-action=name]
// Every ctx is { data, api, refresh } plus `form` (submit) or `target` (click, input).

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

/**
 * Re-renders from state. Rendering replaces the DOM, so the focused field (by id) and caret are restored;
 * otherwise a filter-as-you-type box would lose focus on every key.
 */
function refresh() {
  const active = document.activeElement;
  const focusedId = active && active !== document.body && root.contains(active) ? active.id : "";
  const caret = focusedId ? caretOf(active) : null;

  renderApp(root, state);

  const again = focusedId && document.getElementById(focusedId);
  if (again) {
    again.focus();
    if (caret) {
      try {
        again.setSelectionRange(caret[0], caret[1]);
      } catch {
        // Some input types (number, email, checkbox) have no caret to restore.
      }
    }
  }
}

function caretOf(el) {
  try {
    return typeof el.selectionStart === "number" ? [el.selectionStart, el.selectionEnd] : null;
  } catch {
    return null;
  }
}

function context(extra) {
  return { data: state.screenData[state.screen.id], api, refresh, ...extra };
}

async function run(handler, extra) {
  try {
    await handler(context(extra));
  } catch (err) {
    console.error(err);
  }
}

function syncRoute() {
  state.screen = resolveScreen(window.location.hash, state.me.role);
  // Keep the address bar honest when the requested screen was not available to this Role.
  if (window.location.hash !== `#/${state.screen.id}`) {
    window.history.replaceState(null, "", `#/${state.screen.id}`);
  }
}

function loadScreen() {
  if (state.screen.load) {
    run(state.screen.load.bind(state.screen), {});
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
  if (state.status === "ready") loadScreen();
}

window.addEventListener("hashchange", () => {
  if (state.status !== "ready") return;
  const previous = state.screen;
  syncRoute();
  if (previous === state.screen) return;
  // Lets a screen stop timers and release resources (Reporting's polling and charts) when it is left.
  previous?.leave?.(state.screenData[previous.id]);
  refresh();
  loadScreen();
});

root.addEventListener("submit", (event) => {
  const form = event.target.closest("form[data-action]");
  const handler = form && state.screen?.actions?.[form.dataset.action];
  if (!handler) return;
  event.preventDefault();
  run(handler, { form });
});

root.addEventListener("click", async (event) => {
  const button = event.target.closest("button[data-action]");
  if (!button || button.type === "submit") return;

  if (button.dataset.action === "logout") {
    try {
      await api.logout();
    } catch (err) {
      console.error(err);
    }
    window.location.assign(api.LOGIN_URL);
    return;
  }

  const handler = state.screen?.actions?.[button.dataset.action];
  if (handler) run(handler, { target: button });
});

for (const type of ["input", "change"]) {
  root.addEventListener(type, (event) => {
    const field = event.target.closest("[data-input-action]");
    const handler = field && state.screen?.actions?.[field.dataset.inputAction];
    // Text fields act on "input" (every key); selects and checkboxes on "change".
    const wanted = field && (field.matches("select, input[type=checkbox]") ? "change" : "input");
    if (handler && type === wanted) run(handler, { target: field });
  });
}

start();
