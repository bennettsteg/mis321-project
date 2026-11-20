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
    throw new ApiError(response.status, await serverMessage(response));
  }
  return response.status === 204 ? null : response.json();
}

/** A failed call. `status` is the HTTP status; `message` is the server's own `message` when it sent one. */
export class ApiError extends Error {
  constructor(status, message) {
    super(message || `Request failed (${status}).`);
    this.status = status;
  }
}

async function serverMessage(response) {
  try {
    const body = await response.json();
    return typeof body?.message === "string" ? body.message : null;
  } catch {
    return null;
  }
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

/** Customer Lookup by exact email: { name, orders }. A miss is an ApiError with status 404. */
export function lookupCustomer(email) {
  return post("/api/admin/lookup/customer", { email });
}

/** Order Lookup by Order Confirmation Code: one Order. A miss is an ApiError with status 404. */
export function lookupOrder(code) {
  return post("/api/admin/lookup/order", { code });
}

/** Ends the Staff session on the server. */
export function logout() {
  return post("/api/admin/logout");
}
