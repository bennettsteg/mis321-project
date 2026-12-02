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
    const body = await errorBody(response);
    throw new ApiError(response.status, typeof body?.message === "string" ? body.message : null, body);
  }
  return response.status === 204 ? null : response.json();
}

/**
 * A failed call. `status` is the HTTP status; `message` is the server's own `message` when it sent one; `body` is the
 * parsed JSON body (for a 400, a validation problem whose `errors` maps field names to messages).
 */
export class ApiError extends Error {
  constructor(status, message, body) {
    super(message || `Request failed (${status}).`);
    this.status = status;
    this.body = body ?? null;
  }
}

async function errorBody(response) {
  try {
    return await response.json();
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

/** Every Product with its stock level, plus the Categories and the Low Stock threshold (Manager only). */
export function getProducts() {
  return get("/api/admin/products");
}

/** Saves a Product edit; `edit.version` is the version the editor loaded. A stale one is an ApiError with status 409. */
export function updateProduct(id, edit) {
  return put(`/api/admin/products/${encodeURIComponent(id)}`, edit);
}

/** Requests a Reorder of `quantity` units; returns the Product. A second Pending one is an ApiError with status 409. */
export function createReorder(productId, quantity) {
  return post(`/api/admin/products/${encodeURIComponent(productId)}/reorders`, { quantity });
}

/** Marks a Pending Reorder Received (stock goes up); returns the Product. Already resolved is status 409. */
export function receiveReorder(reorderId) {
  return post(`/api/admin/reorders/${encodeURIComponent(reorderId)}/receive`);
}

/** Cancels a Pending Reorder (stock unchanged); returns the Product. Already resolved is status 409. */
export function cancelReorder(reorderId) {
  return post(`/api/admin/reorders/${encodeURIComponent(reorderId)}/cancel`);
}

/** Reporting KPI tiles: today's revenue and Orders (Manager only). */
export function getKpis() {
  return get("/api/admin/reports/kpis");
}

/** What the Reporting filters can offer: { today, earliestOrderDate, maxRangeDays, presetDays, channels, categories }. */
export function getReportFilters() {
  return get("/api/admin/reports/filters");
}

/**
 * Reporting sales charts (Manager only). `filter` is { days } for a preset range ending today, or { from, to } (store
 * dates, "yyyy-mm-dd") for a custom one; plus optional `channel` ("Online" | "InStore") and `categoryId`.
 */
export function getSales(filter) {
  return get(`/api/admin/reports/sales?${salesQuery(filter)}`);
}

/** The query string for a sales filter; pure, so it can be checked without a network. Empty values are left out. */
export function salesQuery({ days, from, to, channel, categoryId } = {}) {
  const query = new URLSearchParams();
  if (from || to) {
    if (from) query.set("from", from);
    if (to) query.set("to", to);
  } else if (days) {
    query.set("days", String(days));
  }
  if (channel) query.set("channel", channel);
  if (categoryId) query.set("categoryId", String(categoryId));
  return query.toString();
}

/** Reporting inventory section: stock by Category, Low Stock list, stock value, slow movers (Manager only). */
export function getInventory(categoryId) {
  return get(categoryId ? `/api/admin/reports/inventory?categoryId=${encodeURIComponent(categoryId)}` : "/api/admin/reports/inventory");
}

/**
 * The download address of the Inventory report as a file: `format` is "xlsx", "pdf" or "csv". A plain link is enough:
 * it is a GET, and the Staff cookie goes with it.
 */
export function inventoryExportUrl(format, categoryId) {
  const query = new URLSearchParams({ format });
  if (categoryId) query.set("categoryId", String(categoryId));
  return `/api/admin/reports/inventory/export?${query}`;
}

/** Ends the Staff session on the server. */
export function logout() {
  return post("/api/admin/logout");
}
