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

/**
 * The top banner: the store's mark and "Staff Portal" on the left, the screens this Role may see in the middle (the
 * active one marked), and who is signed in on the right: an initials badge, their email, a Role badge and Log out.
 * It stays pinned to the top while the screen scrolls.
 */
function renderHeader(state) {
  const header = document.createElement("header");
  header.className = "global-nav portal-nav";

  const brand = document.createElement("a");
  brand.className = "portal-nav__brand";
  brand.href = "#/";
  brand.setAttribute("aria-label", "Craft Store Staff Portal, home");
  const mark = document.createElement("span");
  mark.className = "portal-nav__mark";
  mark.setAttribute("aria-hidden", "true");
  mark.textContent = "CS";
  const name = document.createElement("span");
  name.className = "global-nav__title portal-nav__name";
  name.textContent = "Craft Store";
  const tag = document.createElement("span");
  tag.className = "portal-nav__tag";
  tag.textContent = "Staff Portal";
  brand.append(mark, name, tag);

  const nav = document.createElement("nav");
  nav.className = "global-nav__links portal-nav__links";
  nav.setAttribute("aria-label", "Staff Portal");
  for (const screen of screensFor(state.me.role)) {
    const link = document.createElement("a");
    link.href = `#/${screen.id}`;
    link.className = "portal-nav__link";
    link.textContent = screen.title;
    if (screen.id === state.screen.id) {
      link.classList.add("portal-nav__link--active");
      link.setAttribute("aria-current", "page");
    }
    nav.append(link);
  }

  const account = document.createElement("div");
  account.className = "global-nav__auth portal-nav__account";

  const avatar = document.createElement("span");
  avatar.className = "portal-nav__avatar";
  avatar.setAttribute("aria-hidden", "true");
  avatar.textContent = initials(state.me.email);

  const who = document.createElement("span");
  who.className = "portal-nav__who";
  const email = document.createElement("span");
  email.className = "global-nav__auth-email portal-nav__email";
  email.textContent = state.me.email;
  const role = document.createElement("span");
  role.className = `portal-nav__role portal-nav__role--${String(state.me.role).toLowerCase()}`;
  role.textContent = state.me.role;
  who.append(email, role);

  const logout = document.createElement("button");
  logout.type = "button";
  logout.className = "global-nav__auth-button";
  logout.dataset.action = "logout";
  logout.textContent = "Log out";

  account.append(avatar, who, logout);
  header.append(brand, nav, account);
  return header;
}

/** "jane.doe@example.com" -> "JD"; "sam@example.com" -> "S". */
export function initials(email) {
  const local = String(email || "").split("@")[0];
  const parts = local.split(/[._\-+]+/).filter(Boolean);
  return parts.slice(0, 2).map((part) => part[0].toUpperCase()).join("") || "?";
}

function message(text, extraClass) {
  const el = document.createElement("p");
  el.className = extraClass ? `portal-message ${extraClass}` : "portal-message";
  el.textContent = text;
  return el;
}
