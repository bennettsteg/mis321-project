// Pure render functions: given the stored state they only write to the DOM. No fetching, no state changes, no
// event listeners (the shell uses delegated handlers attached once in app.js), so calling them again is always safe.

import { screensFor } from "./screens.js";

/** Renders the whole shell into `root`: the nav bar and the active screen. */
export function renderApp(root, state) {
  if (state.status === "loading") {
    root.replaceChildren(message("Loading..."));
    return;
  }
  if (state.status === "error") {
    root.replaceChildren(message(state.error, "portal-message--error"));
    return;
  }

  const header = renderHeader(state);
  const main = document.createElement("main");
  main.className = "portal-main";
  state.screen.render(main, state.screenData[state.screen.id]);

  root.replaceChildren(header, main);
}

function renderHeader(state) {
  const header = document.createElement("header");
  header.className = "global-nav";

  const title = document.createElement("span");
  title.className = "global-nav__title";
  title.textContent = "Craft Store Staff";

  const nav = document.createElement("nav");
  nav.className = "global-nav__links";
  nav.setAttribute("aria-label", "Staff Portal");
  for (const screen of screensFor(state.me.role)) {
    const link = document.createElement("a");
    link.href = `#/${screen.id}`;
    link.textContent = screen.title;
    if (screen.id === state.screen.id) {
      link.className = "portal-nav__link--active";
      link.setAttribute("aria-current", "page");
    }
    nav.append(link);
  }

  const account = document.createElement("div");
  account.className = "global-nav__auth";

  const who = document.createElement("span");
  who.className = "global-nav__auth-email";
  who.textContent = `${state.me.email} (${state.me.role})`;

  const logout = document.createElement("button");
  logout.type = "button";
  logout.className = "global-nav__auth-button";
  logout.dataset.action = "logout";
  logout.textContent = "Log out";

  account.append(who, logout);
  header.append(title, nav, account);
  return header;
}

function message(text, extraClass) {
  const el = document.createElement("p");
  el.className = extraClass ? `portal-message ${extraClass}` : "portal-message";
  el.textContent = text;
  return el;
}
