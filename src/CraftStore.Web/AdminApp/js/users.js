// Users screen (Cashier and Manager): Customer Lookup by exact email and Order Lookup by Order Confirmation Code.
// Both are read-only and exact-match only; there is deliberately no way to list or browse Customers (ADR 0007).
//
// Stored data (one copy, in state.screenData.users):
//   { customer: Lookup, order: Lookup }
//   Lookup = { query, status: "idle" | "loading" | "found" | "notFound" | "error", result, message }
//
// `render` is pure. `actions` are the screen's event handlers: app.js calls them on a form submit with the stored
// data, the submitted form, the api module and refresh(); they change the data and call refresh().

import { pageHeader } from "./ui.js";

const idle = () => ({ query: "", status: "idle", result: null, message: null });

const money = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });
const CHANNEL_LABELS = { Online: "Online", InStore: "In-Store" };

export const usersScreen = {
  id: "users",
  title: "Users",
  roles: ["Cashier", "Manager"],
  initialData: () => ({ customer: idle(), order: idle() }),

  render(container, data) {

    const panels = document.createElement("div");
    panels.className = "lookup-panels";
    panels.append(
      lookupPanel({
        title: "Customer Lookup",
        action: "lookup-customer",
        label: "Customer email",
        inputType: "email",
        placeholder: "name@example.com",
        lookup: data.customer,
        renderResult: renderCustomer
      }),
      lookupPanel({
        title: "Order Lookup",
        action: "lookup-order",
        label: "Order confirmation code",
        inputType: "text",
        placeholder: "CS-7K3P9QXM",
        lookup: data.order,
        renderResult: (order) => renderOrder(order)
      })
    );

    const header = pageHeader({
      eyebrow: "Customers and Orders",
      title: "Users",
      lede: "Look up a Customer by their exact email, or any Order (including a Guest's) by its confirmation code."
    });
    container.replaceChildren(header, panels);
  },

  actions: {
    "lookup-customer": ({ data, form, api, refresh }) =>
      runLookup(data.customer, form, api.lookupCustomer, "Enter an email address.", refresh),
    "lookup-order": ({ data, form, api, refresh }) =>
      runLookup(data.order, form, api.lookupOrder, "Enter a confirmation code.", refresh)
  }
};

/** Runs one lookup, moving its stored Lookup through loading -> found / notFound / error. */
async function runLookup(lookup, form, call, emptyMessage, refresh) {
  const query = (new FormData(form).get("query") || "").toString().trim();
  Object.assign(lookup, { query, result: null, message: null });

  if (!query) {
    Object.assign(lookup, { status: "error", message: emptyMessage });
    refresh();
    return;
  }

  lookup.status = "loading";
  refresh();
  try {
    lookup.result = await call(query);
    lookup.status = "found";
  } catch (err) {
    if (err.status === 404) {
      Object.assign(lookup, { status: "notFound", message: err.message });
    } else if (err.status === 429) {
      Object.assign(lookup, { status: "error", message: "Too many lookups. Wait a minute, then try again." });
    } else if (err.status === 400) {
      Object.assign(lookup, { status: "error", message: emptyMessage });
    } else {
      Object.assign(lookup, { status: "error", message: "The lookup failed. Try again." });
      console.error(err);
    }
  }
  refresh();
}

function lookupPanel({ title, action, label, inputType, placeholder, lookup, renderResult }) {
  const section = document.createElement("section");
  section.className = "lookup-panel";
  section.setAttribute("aria-label", title);

  const form = document.createElement("form");
  form.className = "lookup-form";
  form.dataset.action = action;
  form.noValidate = true;

  const inputId = `${action}-query`;
  const labelEl = document.createElement("label");
  labelEl.htmlFor = inputId;
  labelEl.textContent = label;

  const row = document.createElement("div");
  row.className = "lookup-form__row";

  const input = document.createElement("input");
  input.id = inputId;
  input.name = "query";
  input.type = inputType;
  input.placeholder = placeholder;
  input.autocomplete = "off";
  input.spellcheck = false;
  input.value = lookup.query;
  input.className = "lookup-form__input";

  const button = document.createElement("button");
  button.type = "submit";
  button.className = "lookup-form__button";
  button.textContent = lookup.status === "loading" ? "Looking up..." : "Look up";
  button.disabled = lookup.status === "loading";

  row.append(input, button);
  form.append(labelEl, row);

  const result = document.createElement("div");
  result.className = "lookup-result";
  result.setAttribute("aria-live", "polite");
  if (lookup.status === "found") {
    result.append(renderResult(lookup.result));
  } else if (lookup.status === "notFound") {
    result.append(note(lookup.message, "lookup-note"));
  } else if (lookup.status === "error") {
    result.append(note(lookup.message, "lookup-note lookup-note--error"));
  }

  section.append(heading("h2", title), form, result);
  return section;
}

function renderCustomer(customer) {
  const wrapper = document.createElement("div");
  wrapper.className = "lookup-customer";

  const name = heading("h3", customer.name || "(no name on file)");
  const count = note(
    customer.orders.length === 1 ? "1 order" : `${customer.orders.length} orders`,
    "lookup-customer__count");
  wrapper.append(name, count);

  if (customer.orders.length === 0) {
    wrapper.append(note("This Customer has not placed any Orders.", "lookup-note"));
  }
  for (const order of customer.orders) {
    wrapper.append(renderOrder(order));
  }
  return wrapper;
}

function renderOrder(order) {
  const card = document.createElement("article");
  card.className = "staff-order";

  const header = document.createElement("div");
  header.className = "staff-order__header";

  const code = document.createElement("span");
  code.className = "staff-order__code";
  code.textContent = order.confirmationCode;

  const badges = document.createElement("span");
  badges.className = "staff-order__badges";
  badges.append(
    badge(CHANNEL_LABELS[order.channel] ?? order.channel, "staff-badge"),
    badge(order.status, `staff-badge staff-badge--${order.status.toLowerCase()}`));

  header.append(code, badges);

  const placed = note(`Placed ${new Date(order.placedAtUtc).toLocaleString()}`, "staff-order__date");

  const table = document.createElement("table");
  table.className = "staff-order__lines";
  const head = table.createTHead().insertRow();
  for (const text of ["Item", "Qty", "Price", "Line total"]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = text;
    head.append(th);
  }
  const body = table.createTBody();
  for (const line of order.lines) {
    const row = body.insertRow();
    row.insertCell().textContent = line.productName;
    row.insertCell().textContent = String(line.quantity);
    row.insertCell().textContent = money.format(line.unitPrice);
    row.insertCell().textContent = money.format(line.lineTotal);
  }

  const total = note(`Total ${money.format(order.total)}`, "staff-order__total");

  card.append(header, placed, table, total);
  return card;
}

function heading(level, text) {
  const el = document.createElement(level);
  el.textContent = text;
  return el;
}

function note(text, className) {
  const el = document.createElement("p");
  el.className = className;
  el.textContent = text;
  return el;
}

function badge(text, className) {
  const el = document.createElement("span");
  el.className = className;
  el.textContent = text;
  return el;
}
