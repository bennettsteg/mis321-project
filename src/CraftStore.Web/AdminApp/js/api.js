// The only module that talks to the server. Screens and the shell never call fetch directly.
//
// - Unsafe requests (anything but GET/HEAD/OPTIONS) carry the antiforgery token in X-CSRF-TOKEN. The token is issued
//   by GET /api/admin/me and cached for the session.
// - A 401 means the Staff session is gone: the browser is sent to the login page.

export const LOGIN_URL = "/admin/login";
const ME_URL = "/api/admin/me";
const CSRF_HEADER = "X-CSRF-TOKEN";

let cachedToken = null;

export function isUnsafe(method) {
  return !["GET", "HEAD", "OPTIONS"].includes(method.toUpperCase());
}

/** Builds the fetch options for a request; pure, so it can be checked without a network. */
export function buildRequest(method, body, token) {
  const headers = { Accept: "application/json" };
  const init = { method, headers, credentials: "same-origin" };
  if (isUnsafe(method) && token) {
    headers[CSRF_HEADER] = token;
  }
  if (body !== undefined) {
    headers["Content-Type"] = "application/json";
    init.body = JSON.stringify(body);
  }
  return init;
}

function redirectToLogin() {
  window.location.assign(LOGIN_URL);
}

async function send(method, url, body) {
  const token = isUnsafe(method) ? await antiforgeryToken() : null;
  const response = await fetch(url, buildRequest(method, body, token));

  if (response.status === 401) {
    redirectToLogin();
    throw new Error("Your session has ended. Redirecting to sign in.");
  }
  if (!response.ok) {
    throw new Error(`Request failed (${response.status}).`);
  }
  return response.status === 204 ? null : response.json();
}

async function antiforgeryToken() {
  if (!cachedToken) {
    cachedToken = (await getMe()).antiforgeryToken;
  }
  return cachedToken;
}

export const get = (url) => send("GET", url);
export const post = (url, body) => send("POST", url, body);
export const put = (url, body) => send("PUT", url, body);
export const del = (url) => send("DELETE", url);

/** The signed-in Staff member: { email, role, antiforgeryToken }. */
export async function getMe() {
  const me = await get(ME_URL);
  cachedToken = me.antiforgeryToken;
  return me;
}

/** Ends the Staff session on the server. */
export function logout() {
  return post("/api/admin/logout");
}
