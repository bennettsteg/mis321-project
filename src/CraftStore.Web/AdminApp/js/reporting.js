// Reporting screen (Manager only): KPI tiles, sales charts and the inventory section, refreshed about every 30
// seconds while visible.
//
// Stored data (one copy, in state.screenData.reporting):
//   days          the preset sales range (7, 30 or 90), or null while a custom range is applied
//   custom        the applied custom range { from, to } (store dates, "yyyy-mm-dd"), or null
//   draft         the custom range being typed { from, to }, and showCustom whether that form is open
//   rangeError    why the typed custom range was refused, or null
//   channel       "" (all), "Online" or "InStore": narrows the sales section
//   categoryId    "" (all) or a Category id: narrows the sales and inventory sections and the inventory export
//   filters       what the filters can offer (GET /api/admin/reports/filters), loaded once
//   updating      true while a refresh after a filter change is in flight (the old numbers stay, marked as updating)
//   exportOpen    whether the export menu is open
//   notice        a one-off message shown until the next refresh, or null
//   status        "idle" | "loading" | "ready" | "error"   ("error" only when nothing has ever loaded)
//   kpis, sales, inventory   the last successful responses (see Contracts/Admin/ReportDtos.cs)
//   lastUpdated   Date of the last successful refresh
//   failedAt      Date of the last failed refresh, while the numbers on screen are older than it; else null
//
// Polling: a 30-second timer runs only while this screen is shown AND the browser tab is visible. Hiding the tab
// stops it; showing the tab refreshes at once and restarts it; leaving the screen (leave()) stops it for good.
//
// Charts: render() stays a function of the data - it builds the page, including an empty <canvas> per chart and a
// data table under each. Chart.js needs its canvas attached to the page to measure it, so the charts are drawn on
// the next animation frame, after the shell has attached the page. Each re-render destroys the previous charts.
// Colors come from DESIGN.md tokens read off the page's CSS variables; nothing here hardcodes a color.

import { pageHeader } from "./ui.js";

export const POLL_INTERVAL_MS = 30_000;
export const DAY_RANGES = [7, 30, 90];
export const DEFAULT_DAYS = 30;

const money = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });
const wholeMoney = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD", maximumFractionDigits: 0 });
const count = new Intl.NumberFormat("en-US");
const CHANNEL_LABELS = { Online: "Online", InStore: "In-Store" };
const EXPORT_FORMATS = [
  { format: "xlsx", label: "Excel workbook", detail: ".xlsx, one sheet per table" },
  { format: "pdf", label: "PDF document", detail: ".pdf, ready to print" },
  { format: "csv", label: "CSV file", detail: ".csv, for any spreadsheet" }
];

// Polling and chart state lives outside the stored data: it is about this browser tab, not about the numbers.
const poller = { ctx: null, timer: null, requestId: 0 };
let charts = [];

export const reportingScreen = {
  id: "reporting",
  title: "Reporting",
  roles: ["Manager"],
  initialData: () => ({
    days: DEFAULT_DAYS, custom: null, draft: { from: "", to: "" }, showCustom: false, rangeError: null,
    channel: "", categoryId: "", filters: null, updating: false, exportOpen: false, notice: null,
    status: "idle", kpis: null, sales: null, inventory: null, lastUpdated: null, failedAt: null
  }),

  load(ctx) {
    poller.ctx = ctx;
    document.addEventListener("visibilitychange", onVisibilityChange);
    return refreshNow();
  },

  leave(data) {
    stopTimer();
    document.removeEventListener("visibilitychange", onVisibilityChange);
    poller.ctx = null;
    poller.requestId++;   // ignore any response still in flight
    if (data) {
      data.updating = false;
      data.exportOpen = false;
    }
    destroyCharts();
  },

  render(container, data) {
    destroyCharts();

    if (data.status === "idle" || data.status === "loading") {
      container.replaceChildren(banner(data, false), note("Loading reports...", "report-note"));
      return;
    }
    if (data.status === "error") {
      container.replaceChildren(
        banner(data, false),
        note("The reports could not be loaded.", "report-note report-note--error"),
        actionButton("Try again", "refresh-reports", "report-button"));
      return;
    }

    const specs = [];
    const body = document.createElement("div");
    body.className = ["report-body", data.failedAt && "report-body--stale", data.updating && "report-body--updating"].filter(Boolean).join(" ");
    body.setAttribute("aria-busy", String(Boolean(data.updating)));
    body.append(renderKpis(data), renderSales(data, specs), renderInventory(data, specs));

    container.replaceChildren(banner(data, true), renderFilters(data), renderStatus(data), body);
    requestAnimationFrame(() => mountCharts(specs));
  },

  actions: {
    "set-days": ({ data, target }) => {
      const days = Number(target.dataset.days);
      if (!DAY_RANGES.includes(days) || (days === data.days && !data.custom)) return;
      Object.assign(data, { days, custom: null, showCustom: false, rangeError: null });
      return refreshNow();
    },
    "show-custom": ({ data, refresh }) => {
      data.showCustom = !data.showCustom;
      data.rangeError = null;
      if (data.showCustom) {
        data.draft = { from: data.custom?.from ?? data.sales?.from ?? "", to: data.custom?.to ?? data.sales?.to ?? "" };
      }
      refresh();
      if (data.showCustom) document.getElementById("report-from")?.focus();
    },
    "range-field": ({ data, target }) => {
      if (target.name === "from" || target.name === "to") data.draft[target.name] = target.value;
    },
    "apply-range": ({ data, form, refresh }) => {
      const from = form.elements.from.value;
      const to = form.elements.to.value;
      data.draft = { from, to };
      data.rangeError = validateRange(from, to, data.filters);
      if (data.rangeError) {
        refresh();
        document.getElementById(data.rangeError.field === "to" ? "report-to" : "report-from")?.focus();
        return;
      }
      Object.assign(data, { custom: { from, to }, days: null, showCustom: false });
      return refreshNow();
    },
    "cancel-custom": ({ data, refresh }) => {
      data.showCustom = false;
      data.rangeError = null;
      refresh();
    },
    "set-channel": ({ data, target }) => {
      if (target.value === data.channel) return;
      data.channel = target.value;
      return refreshNow();
    },
    "set-category": ({ data, target }) => {
      if (target.value === data.categoryId) return;
      data.categoryId = target.value;
      return refreshNow();
    },
    "reset-filters": ({ data }) => {
      Object.assign(data, { days: DEFAULT_DAYS, custom: null, showCustom: false, rangeError: null, channel: "", categoryId: "" });
      return refreshNow();
    },
    "toggle-export": ({ data, refresh }) => {
      data.exportOpen = !data.exportOpen;
      refresh();
      if (data.exportOpen) document.querySelector(".report-export__item")?.focus();
    },
    "export-inventory": ({ data, api, target, refresh }) => {
      const format = target.dataset.format;
      if (!EXPORT_FORMATS.some((f) => f.format === format)) return;
      data.exportOpen = false;
      refresh();
      // The response is an attachment, so the browser downloads it and stays on this page.
      window.location.assign(api.inventoryExportUrl(format, data.categoryId));
    },
    "refresh-reports": () => refreshNow()
  }
};

/** The sales filter to ask the server for: { days } or { from, to }, plus channel and categoryId. */
export function salesFilterOf(data) {
  const range = data.custom ? { from: data.custom.from, to: data.custom.to } : { days: data.days ?? DEFAULT_DAYS };
  return { ...range, channel: data.channel || undefined, categoryId: data.categoryId || undefined };
}

/** True when any filter differs from the default (last 30 days, every Channel, every Category). */
export function hasFilters(data) {
  return Boolean(data.custom || (data.days ?? DEFAULT_DAYS) !== DEFAULT_DAYS || data.channel || data.categoryId);
}

/**
 * Why a custom range can't be used, as { field, message }, or null when it is fine. Mirrors the server's rules: both
 * dates, start on or before end, end no later than today, at most `maxRangeDays` days.
 */
export function validateRange(from, to, filters) {
  const isoDate = /^\d{4}-\d{2}-\d{2}$/;
  if (!from || !isoDate.test(from)) return { field: "from", message: "Enter a start date." };
  if (!to || !isoDate.test(to)) return { field: "to", message: "Enter an end date." };
  if (to < from) return { field: "to", message: "The end date must be on or after the start date." };
  if (filters?.today && to > filters.today) return { field: "to", message: "The end date can't be in the future." };
  const max = filters?.maxRangeDays ?? 366;
  const days = Math.round((storeDate(to) - storeDate(from)) / 86_400_000) + 1;
  if (days > max) return { field: "from", message: `Choose a range of at most ${max} days.` };
  return null;
}

// ---- polling ----

function onVisibilityChange() {
  if (!poller.ctx) return;
  if (document.hidden) {
    stopTimer();
  } else {
    refreshNow();
  }
}

function stopTimer() {
  clearTimeout(poller.timer);
  poller.timer = null;
}

function scheduleNext() {
  stopTimer();
  if (poller.ctx && !document.hidden) {
    poller.timer = setTimeout(refreshNow, POLL_INTERVAL_MS);
  }
}

/**
 * Fetches every report once, then schedules the next refresh. A slower, older response never overwrites a newer one.
 * `notice` is a message to show above the numbers until the next refresh (used when refused filters were reset).
 */
async function refreshNow(notice = null) {
  const ctx = poller.ctx;
  if (!ctx) return;
  const { data, api, refresh } = ctx;
  const requestId = ++poller.requestId;
  stopTimer();
  data.notice = typeof notice === "string" ? notice : null;

  if (!data.kpis) {
    data.status = "loading";
  } else if (data.sales && !matchesFilters(data)) {
    data.updating = true;   // a filter changed: keep the old numbers on screen, marked as updating
  }
  refresh();

  try {
    const [kpis, sales, inventory, filters] = await Promise.all([
      api.getKpis(),
      api.getSales(salesFilterOf(data)),
      api.getInventory(data.categoryId),
      data.filters ? Promise.resolve(data.filters) : api.getReportFilters()
    ]);
    if (requestId !== poller.requestId) return;
    Object.assign(data, { kpis, sales, inventory, filters, status: "ready", lastUpdated: new Date(), failedAt: null, updating: false });
  } catch (err) {
    if (requestId !== poller.requestId) return;
    console.error(err);
    data.updating = false;
    if (err?.status === 400 && data.kpis) {
      // The server refused the filter (e.g. a Category that was just removed): go back to the defaults.
      Object.assign(data, { days: DEFAULT_DAYS, custom: null, showCustom: false, channel: "", categoryId: "" });
      return refreshNow(`Those filters couldn't be used (${err.message}), so the defaults are shown.`);
    }
    if (data.kpis) {
      data.failedAt = new Date();   // keep the old numbers, but say plainly they are old
    } else {
      data.status = "error";
    }
  }
  refresh();
  scheduleNext();
}

/** Whether the numbers on screen are for the filters now chosen. */
function matchesFilters(data) {
  const { sales, inventory } = data;
  const range = data.custom
    ? sales.from === data.custom.from && sales.to === data.custom.to
    : sales.days === (data.days ?? DEFAULT_DAYS) && sales.to === data.kpis?.today;
  const category = String(sales.categoryId ?? "") === String(data.categoryId) && String(inventory?.categoryId ?? "") === String(data.categoryId);
  return range && (sales.channel ?? "") === data.channel && category;
}

// ---- banner and filters ----

/** The page header: what the numbers cover, plus the export menu and Refresh once there is something to act on. */
function banner(data, ready) {
  return pageHeader({
    eyebrow: "Manager dashboard",
    title: "Reporting",
    lede: ready ? `Showing ${describeFilters(data)}.` : "Sales and inventory for the store, Online and In-Store.",
    actions: ready ? [renderExport(data), actionButton("Refresh", "refresh-reports", "report-button")] : []
  });
}

function describeFilters(data) {
  const parts = [rangeLabel(data)];
  parts.push(data.channel ? `${CHANNEL_LABELS[data.channel] ?? data.channel} only` : "all Channels");
  parts.push(data.categoryId ? categoryName(data) : "all Categories");
  return parts.join(" · ");
}

/** The range the sales on screen cover: "last 30 days" when it ends today, else "Nov 1 – Nov 30, 2026". */
function rangeLabel(data) {
  const { sales } = data;
  if (!sales) return "";
  return sales.to === data.kpis?.today ? `last ${sales.days} days` : `${shortDate(sales.from)} – ${longDateNoWeekday(sales.to)}`;
}

function categoryName(data) {
  const id = String(data.categoryId);
  return data.filters?.categories.find((c) => String(c.id) === id)?.name ?? "the chosen Category";
}

function renderExport(data) {
  const wrap = document.createElement("div");
  wrap.className = "report-export";

  const toggle = actionButton("Export inventory", "toggle-export", "report-button report-export__toggle");
  toggle.id = "report-export-toggle";
  toggle.setAttribute("aria-expanded", String(Boolean(data.exportOpen)));
  toggle.setAttribute("aria-controls", "report-export-menu");
  wrap.append(toggle);

  if (data.exportOpen) {
    const menu = document.createElement("div");
    menu.className = "report-export__menu";
    menu.id = "report-export-menu";
    menu.append(note(`Inventory report · ${data.categoryId ? categoryName(data) : "all Categories"}`, "report-export__heading"));
    const list = document.createElement("ul");
    for (const { format, label, detail } of EXPORT_FORMATS) {
      const item = document.createElement("li");
      const b = actionButton("", "export-inventory", "report-export__item");
      b.dataset.format = format;
      const strong = document.createElement("span");
      strong.className = "report-export__label";
      strong.textContent = label;
      const small = document.createElement("span");
      small.className = "report-export__detail";
      small.textContent = detail;
      b.append(strong, small);
      item.append(b);
      list.append(item);
    }
    menu.append(list);
    wrap.append(menu);
  }
  return wrap;
}

function renderFilters(data) {
  const bar = document.createElement("section");
  bar.className = "report-filters";
  bar.setAttribute("aria-label", "Report filters");

  const row = document.createElement("div");
  row.className = "report-filters__row";

  const rangeField = document.createElement("div");
  rangeField.className = "report-filter";
  const rangeLabelEl = note("Date range", "report-filter__label");
  rangeLabelEl.id = "report-range-label";
  const ranges = document.createElement("div");
  ranges.className = "report-ranges";
  ranges.setAttribute("role", "group");
  ranges.setAttribute("aria-labelledby", "report-range-label");
  for (const days of DAY_RANGES) {
    const b = actionButton(`${days} days`, "set-days", "report-range");
    b.dataset.days = String(days);
    b.setAttribute("aria-pressed", String(!data.custom && days === data.days));
    ranges.append(b);
  }
  const custom = actionButton(data.custom ? `${shortDate(data.custom.from)} – ${shortDate(data.custom.to)}` : "Custom", "show-custom", "report-range");
  custom.id = "report-custom-toggle";
  custom.setAttribute("aria-pressed", String(Boolean(data.custom)));
  custom.setAttribute("aria-expanded", String(Boolean(data.showCustom)));
  ranges.append(custom);
  rangeField.append(rangeLabelEl, ranges);

  const channels = (data.filters?.channels ?? ["Online", "InStore"]).map((c) => [c, CHANNEL_LABELS[c] ?? c]);
  const categories = (data.filters?.categories ?? []).map((c) => [String(c.id), c.name]);

  row.append(
    rangeField,
    selectField("report-channel", "Channel", "set-channel", data.channel, [["", "All Channels"], ...channels]),
    selectField("report-category", "Category", "set-category", String(data.categoryId), [["", "All Categories"], ...categories]));
  if (hasFilters(data)) row.append(actionButton("Reset filters", "reset-filters", "report-quiet"));
  bar.append(row);

  if (data.showCustom) bar.append(renderCustomRange(data));
  bar.append(note("The today tiles always cover the whole store. Channel applies to sales; Category to sales, inventory and the export.",
    "report-filters__hint"));
  return bar;
}

function renderCustomRange(data) {
  const form = document.createElement("form");
  form.className = "report-custom";
  form.dataset.action = "apply-range";
  form.noValidate = true;
  form.setAttribute("aria-label", "Custom date range");

  const error = data.rangeError;
  const field = (id, name, label, value) => {
    const wrap = document.createElement("div");
    wrap.className = "form-field";
    const l = document.createElement("label");
    l.htmlFor = id;
    l.textContent = label;
    const input = document.createElement("input");
    input.type = "date";
    input.id = id;
    input.name = name;
    input.value = value;
    input.dataset.inputAction = "range-field";
    if (data.filters?.today) input.max = data.filters.today;
    if (data.filters?.earliestOrderDate) input.min = data.filters.earliestOrderDate;
    if (error?.field === name) {
      input.setAttribute("aria-invalid", "true");
      input.setAttribute("aria-describedby", "report-range-error");
    }
    wrap.append(l, input);
    return wrap;
  };

  const buttons = document.createElement("div");
  buttons.className = "report-custom__buttons";
  const apply = document.createElement("button");
  apply.type = "submit";
  apply.className = "report-primary";
  apply.textContent = "Apply range";
  buttons.append(apply, actionButton("Cancel", "cancel-custom", "report-button"));

  form.append(field("report-from", "from", "From", data.draft.from), field("report-to", "to", "To", data.draft.to), buttons);
  if (error) {
    const p = note(error.message, "form-field__error report-custom__error");
    p.id = "report-range-error";
    p.setAttribute("role", "alert");
    form.append(p);
  }
  const max = data.filters?.maxRangeDays ?? 366;
  form.append(note(`Up to ${max} days, ending today at the latest${data.filters?.earliestOrderDate ? `; the first Order was on ${longDateNoWeekday(data.filters.earliestOrderDate)}` : ""}.`,
    "report-custom__hint"));
  return form;
}

function selectField(id, label, action, value, options) {
  const wrap = document.createElement("div");
  wrap.className = "report-filter form-field";
  const l = document.createElement("label");
  l.htmlFor = id;
  l.className = "report-filter__label";
  l.textContent = label;
  const select = document.createElement("select");
  select.id = id;
  select.dataset.inputAction = action;
  for (const [optionValue, text] of options) {
    const option = document.createElement("option");
    option.value = optionValue;
    option.textContent = text;
    option.selected = optionValue === value;
    select.append(option);
  }
  wrap.append(l, select);
  return wrap;
}

// ---- sections ----

function renderStatus(data) {
  const bar = document.createElement("div");
  bar.className = "report-status";

  const status = document.createElement("p");
  status.className = "report-updated";
  status.setAttribute("aria-live", "polite");
  status.textContent = data.updating
    ? "Updating for the new filters..."
    : `Updated ${time(data.lastUpdated)} · refreshes every 30 seconds while this tab is open`;

  bar.append(status);
  if (data.notice) {
    const notice = note(data.notice, "report-notice");
    notice.setAttribute("role", "status");
    bar.append(notice);
  }

  if (data.failedAt) {
    const problem = document.createElement("div");
    problem.className = "report-problem";
    problem.setAttribute("role", "alert");
    problem.append(
      note(`Couldn't refresh at ${time(data.failedAt)}. The numbers below are from ${time(data.lastUpdated)} and may be out of date.`,
        "report-problem__text"),
      actionButton("Try now", "refresh-reports", "report-button"));
    bar.append(problem);
  }
  return bar;
}

function renderKpis(data) {
  const { kpis, sales } = data;
  const tiles = document.createElement("section");
  tiles.className = "report-kpis";
  tiles.setAttribute("aria-label", "Today at a glance");
  tiles.append(
    kpiTile("Revenue today", money.format(kpis.revenueToday), "Merchandise sales so far today, whole store"),
    kpiTile("Orders today", count.format(kpis.ordersToday), "Online and In-Store"),
    kpiTile(`Average order value · ${rangeLabel(data)}`, money.format(sales.totals.averageOrderValue),
      `${count.format(sales.totals.orders)} orders, ${money.format(sales.totals.revenue)} revenue`),
    kpiTile("Low Stock products", count.format(kpis.lowStockCount),
      `${data.inventory.lowStockThreshold} or fewer units · plus ${count.format(kpis.outOfStockCount)} out of stock`,
      kpis.lowStockCount + kpis.outOfStockCount > 0 ? "report-kpi--attention" : ""));
  return tiles;
}

function renderInventory(data, specs) {
  const inv = data.inventory;
  const section = document.createElement("section");
  section.className = "report-section";
  section.setAttribute("aria-label", "Inventory");

  const header = document.createElement("div");
  header.className = "report-section__header";
  header.append(
    heading("h2", data.categoryId ? `Inventory · right now · ${categoryName(data)}` : "Inventory · right now"),
    note("Stock value is retail value: units on hand times the current price (the store records no cost price).",
      "report-section__note"));

  const tiles = document.createElement("div");
  tiles.className = "report-kpis report-kpis--inline";
  tiles.append(
    kpiTile("Total stock value", money.format(inv.totalStockValue), `${count.format(inv.totalUnits)} units on hand`),
    kpiTile("Out of stock", count.format(inv.outOfStockCount), "Products with no units on hand",
      inv.outOfStockCount > 0 ? "report-kpi--attention" : ""),
    kpiTile(`Slow movers · ${inv.slowMoverDays} days`, count.format(inv.slowMovers.length),
      `In stock with no sale in ${inv.slowMoverDays} days · ${money.format(inv.slowMovers.reduce((sum, s) => sum + s.stockValue, 0))} tied up`));

  const grid = document.createElement("div");
  grid.className = "report-grid";
  const biggest = inv.categories[0];
  grid.append(
    chartCard(specs, {
      id: "chart-stock-by-category",
      title: "Stock by Category",
      summary: biggest ? `Units on hand per Category; most in ${biggest.name} (${count.format(biggest.units)}).` : "No stock.",
      config: horizontalBarConfig(inv.categories.map((c) => c.name), inv.categories.map((c) => c.units), "Units", count.format, count.format),
      table: {
        headers: ["Category", "Units", "Stock value", "Products"],
        rows: inv.categories.map((c) => [c.name, count.format(c.units), money.format(c.value), count.format(c.products)])
      },
      tall: true
    }),
    listCard({
      title: "Low Stock and out of stock",
      summary: inv.lowStock.length
        ? `${inv.lowStockCount} Low Stock (${inv.lowStockThreshold} or fewer units) and ${inv.outOfStockCount} out of stock, fewest first.`
        : "Every Product is above the Low Stock threshold.",
      headers: ["Product", "Category", "Aisle", "Stock"],
      rows: inv.lowStock.map((item) => [
        item.name,
        item.categoryName,
        item.aisle,
        stockCell(item)
      ]),
      footer: inv.lowStock.length ? link("#/products", "Reorder from the Products page") : null
    })
  );

  const slow = listCard({
    title: `Slow movers · no sale in ${inv.slowMoverDays} days`,
    summary: inv.slowMovers.length
      ? "In stock but unsold in that time, most stock value first. Returned orders don't count as sales."
      : `Every in-stock Product sold at least once in the last ${inv.slowMoverDays} days.`,
    headers: ["Product", "Category", "Units", "Stock value", "Last sold"],
    rows: inv.slowMovers.map((s) => [
      s.name, s.categoryName, count.format(s.stockQuantity), money.format(s.stockValue), s.lastSoldOn ? longDate(s.lastSoldOn) : "Never"
    ]),
    wide: true
  });
  grid.append(slow);

  section.append(header, tiles, grid);
  return section;
}

function stockCell(item) {
  const cell = document.createElement("span");
  cell.className = "report-stock";
  cell.append(String(item.stockQuantity), " ");
  const badge = document.createElement("span");
  badge.className = `stock-badge stock-badge--${item.stockLevel.toLowerCase()}`;
  badge.textContent = item.stockLevel === "Out" ? "Out of stock" : "Low stock";
  cell.append(badge);
  if (item.pendingReorderQuantity) {
    cell.append(note(`Reorder pending: ${item.pendingReorderQuantity} units`, "products-table__pending"));
  }
  return cell;
}

/** A card holding a plain table (no chart). Cells may be text or DOM nodes. */
function listCard({ title, summary, headers, rows, footer, wide }) {
  const card = document.createElement("figure");
  card.className = wide ? "report-card report-card--wide" : "report-card";

  const caption = document.createElement("figcaption");
  caption.append(heading("h3", title), note(summary, "report-card__summary"));
  card.append(caption);

  if (rows.length) {
    const scroller = document.createElement("div");
    scroller.className = "report-list";
    const table = document.createElement("table");
    const head = table.createTHead().insertRow();
    for (const text of headers) {
      const th = document.createElement("th");
      th.scope = "col";
      th.textContent = text;
      head.append(th);
    }
    const body = table.createTBody();
    for (const row of rows) {
      const tr = body.insertRow();
      row.forEach((value, i) => {
        const cell = i === 0 ? document.createElement("th") : document.createElement("td");
        if (i === 0) cell.scope = "row";
        if (value instanceof Node) cell.append(value); else cell.textContent = value;
        tr.append(cell);
      });
    }
    scroller.append(table);
    card.append(scroller);
  }
  if (footer) card.append(footer);
  return card;
}

function link(href, text) {
  const p = document.createElement("p");
  p.className = "report-card__footer";
  const a = document.createElement("a");
  a.href = href;
  a.textContent = text;
  p.append(a);
  return p;
}

function renderSales(data, specs) {
  const { sales } = data;
  const section = document.createElement("section");
  section.className = "report-section";
  section.setAttribute("aria-label", "Sales");

  const header = document.createElement("div");
  header.className = "report-section__header";
  header.append(
    heading("h2", `Sales · ${rangeLabel(data)}`),
    note(`${longDate(sales.from)} – ${longDate(sales.to)}` +
      (sales.channel ? `, ${CHANNEL_LABELS[sales.channel] ?? sales.channel} only` : "") +
      (sales.categoryId ? `, ${categoryName(data)} only (an Order counts its lines in that Category)` : "") +
      ". Revenue is merchandise sales before tax and shipping; returned orders are left out.", "report-section__note"));

  const grid = document.createElement("div");
  grid.className = "report-grid";

  const dayLabels = sales.daily.map((d) => shortDate(d.date));
  const dayRows = sales.daily.map((d) => [longDate(d.date), money.format(d.revenue), count.format(d.orders), money.format(d.averageOrderValue)]);
  const dayHeaders = ["Day", "Revenue", "Orders", "Avg order value"];

  grid.append(
    chartCard(specs, {
      id: "chart-revenue",
      title: "Revenue over time",
      summary: `Revenue per day, ${money.format(sales.totals.revenue)} in total.`,
      config: lineConfig(dayLabels, sales.daily.map((d) => d.revenue), "Revenue", money.format, wholeMoney.format),
      table: { headers: dayHeaders, rows: dayRows },
      wide: true
    }),
    chartCard(specs, {
      id: "chart-orders",
      title: "Orders over time",
      summary: `Orders per day, ${count.format(sales.totals.orders)} in total.`,
      config: barConfig(dayLabels, sales.daily.map((d) => d.orders), "Orders", (v) => count.format(v), (v) => count.format(v)),
      table: { headers: dayHeaders, rows: dayRows }
    }),
    chartCard(specs, {
      id: "chart-aov",
      title: "Average order value",
      summary: `Average order value per day; ${money.format(sales.totals.averageOrderValue)} across the range. Days with no orders show 0.`,
      config: lineConfig(dayLabels, sales.daily.map((d) => d.averageOrderValue), "Average order value", money.format, wholeMoney.format),
      table: { headers: dayHeaders, rows: dayRows }
    }),
    chartCard(specs, {
      id: "chart-channels",
      title: "Online vs In-Store",
      summary: channelSummary(sales.channels),
      config: channelConfig(sales.channels),
      table: {
        headers: ["Channel", "Revenue", "Share", "Orders"],
        rows: sales.channels.map((c) => [CHANNEL_LABELS[c.channel] ?? c.channel, money.format(c.revenue), share(c.revenue, sales.totals.revenue), count.format(c.orders)])
      }
    }),
    chartCard(specs, {
      id: "chart-top-products",
      title: `Top ${sales.topProducts.length || ""} products by revenue`.replace("  ", " "),
      summary: sales.topProducts.length ? `Best seller: ${sales.topProducts[0].name}, ${money.format(sales.topProducts[0].revenue)}.` : "No sales in this range.",
      config: horizontalBarConfig(sales.topProducts.map((p) => p.name), sales.topProducts.map((p) => p.revenue), "Revenue"),
      table: {
        headers: ["Product", "Revenue", "Units"],
        rows: sales.topProducts.map((p) => [p.name, money.format(p.revenue), count.format(p.units)])
      },
      tall: true
    }),
    chartCard(specs, {
      id: "chart-categories",
      title: "Revenue by Category",
      summary: sales.categories.length ? `Largest: ${sales.categories[0].name}, ${money.format(sales.categories[0].revenue)}.` : "",
      config: horizontalBarConfig(sales.categories.map((c) => c.name), sales.categories.map((c) => c.revenue), "Revenue"),
      table: {
        headers: ["Category", "Revenue", "Share"],
        rows: sales.categories.map((c) => [c.name, money.format(c.revenue), share(c.revenue, sales.totals.revenue)])
      },
      tall: true
    })
  );

  section.append(header, grid);
  return section;
}

function channelSummary(channels) {
  const total = channels.reduce((sum, c) => sum + c.revenue, 0);
  return channels.map((c) => `${CHANNEL_LABELS[c.channel] ?? c.channel} ${share(c.revenue, total)}`).join(", ") + " of revenue.";
}

// ---- chart configs (Chart.js 4) ----

/** DESIGN.md tokens, read from the CSS variables tokens.css defines. */
function tokens() {
  const css = getComputedStyle(document.documentElement);
  const v = (name) => css.getPropertyValue(name).trim();
  return {
    primary: v("--color-primary"),
    secondary: v("--color-secondary"),
    ink: v("--color-ink"),
    muted: v("--color-body-muted"),
    grid: v("--color-divider"),
    surface: v("--color-surface"),
    onDark: v("--color-on-dark"),
    font: v("--font-family-text"),
    caption: Number.parseFloat(v("--type-caption-size")) || 12
  };
}

function baseOptions(t, valueFormat, axisFormat, horizontal = false) {
  const valueAxis = {
    beginAtZero: true,
    grid: { color: t.grid, drawTicks: false },
    border: { display: false },
    ticks: { color: t.muted, padding: 6, maxTicksLimit: 6, callback: (value) => axisFormat(value) }
  };
  const categoryAxis = {
    grid: { display: false },
    border: { color: t.grid },
    ticks: { color: t.muted, padding: 4, autoSkip: true, maxRotation: 0, ...(horizontal ? { autoSkip: false } : { maxTicksLimit: 8 }) }
  };
  return {
    responsive: true,
    maintainAspectRatio: false,
    animation: false,   // the page redraws every 30 seconds; motion would read as change
    indexAxis: horizontal ? "y" : "x",
    interaction: { mode: "index", intersect: false, axis: horizontal ? "y" : "x" },
    plugins: {
      legend: { display: false },   // single series: the card title names it
      tooltip: {
        backgroundColor: t.ink,
        titleColor: t.onDark,
        bodyColor: t.onDark,
        displayColors: false,
        padding: 8,
        callbacks: { label: (item) => `${item.dataset.label}: ${valueFormat(horizontal ? item.parsed.x : item.parsed.y)}` }
      }
    },
    scales: horizontal ? { x: valueAxis, y: categoryAxis } : { x: categoryAxis, y: valueAxis }
  };
}

function lineConfig(labels, values, label, valueFormat, axisFormat) {
  const t = tokens();
  return {
    type: "line",
    data: {
      labels,
      datasets: [{
        label, data: values,
        borderColor: t.primary, backgroundColor: t.primary,
        borderWidth: 2, tension: 0, fill: false,
        pointRadius: 0, pointHoverRadius: 5, pointHoverBorderColor: t.surface, pointHoverBorderWidth: 2, pointHitRadius: 12
      }]
    },
    options: baseOptions(t, valueFormat, axisFormat)
  };
}

function barConfig(labels, values, label, valueFormat, axisFormat) {
  const t = tokens();
  return {
    type: "bar",
    data: { labels, datasets: [{ label, data: values, ...barStyle(t, t.primary) }] },
    options: baseOptions(t, valueFormat, axisFormat)
  };
}

function horizontalBarConfig(labels, values, label, valueFormat = money.format, axisFormat = wholeMoney.format) {
  const t = tokens();
  return {
    type: "bar",
    data: { labels, datasets: [{ label, data: values, ...barStyle(t, t.primary) }] },
    options: baseOptions(t, valueFormat, axisFormat, true)
  };
}

/** Two bars, one per Channel, each in its own fixed hue (Online = primary, In-Store = secondary); the axis names them. */
function channelConfig(channels) {
  const t = tokens();
  const hue = { Online: t.primary, InStore: t.secondary };
  return {
    type: "bar",
    data: {
      labels: channels.map((c) => CHANNEL_LABELS[c.channel] ?? c.channel),
      datasets: [{ label: "Revenue", data: channels.map((c) => c.revenue), ...barStyle(t, channels.map((c) => hue[c.channel] ?? t.primary)) }]
    },
    options: baseOptions(t, money.format, wholeMoney.format, true)
  };
}

/** Thin bars with 4px rounded data-ends, anchored square to the baseline, and a 2px surface gap between neighbours. */
function barStyle(t, color) {
  return {
    backgroundColor: color,
    hoverBackgroundColor: color,
    borderColor: t.surface,
    borderWidth: 1,
    borderRadius: 4,
    borderSkipped: "start",
    categoryPercentage: 0.8,
    barPercentage: 0.9,
    maxBarThickness: 28
  };
}

function mountCharts(specs) {
  destroyCharts();
  if (typeof window.Chart !== "function") return;   // tables below each chart still show the numbers
  const t = tokens();
  window.Chart.defaults.font.family = t.font;
  window.Chart.defaults.font.size = t.caption;
  window.Chart.defaults.color = t.muted;
  for (const spec of specs) {
    const canvas = document.getElementById(spec.id);
    if (canvas?.isConnected) charts.push(new window.Chart(canvas, spec.config));
  }
}

function destroyCharts() {
  for (const chart of charts) chart.destroy();
  charts = [];
}

// ---- DOM helpers ----

function chartCard(specs, { id, title, summary, config, table, wide, tall }) {
  const card = document.createElement("figure");
  card.className = ["report-card", wide && "report-card--wide"].filter(Boolean).join(" ");

  const caption = document.createElement("figcaption");
  caption.append(heading("h3", title), note(summary, "report-card__summary"));

  const plot = document.createElement("div");
  plot.className = tall ? "report-card__plot report-card__plot--tall" : "report-card__plot";
  const canvas = document.createElement("canvas");
  canvas.id = id;
  canvas.setAttribute("role", "img");
  canvas.setAttribute("aria-label", `${title}. ${summary} The data table below has every value.`);
  plot.append(canvas);

  card.append(caption, plot, dataTable(table));
  specs.push({ id, config });
  return card;
}

function dataTable({ headers, rows }) {
  const details = document.createElement("details");
  details.className = "report-table";
  const summary = document.createElement("summary");
  summary.textContent = "Show data table";

  const table = document.createElement("table");
  const head = table.createTHead().insertRow();
  for (const text of headers) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = text;
    head.append(th);
  }
  const body = table.createTBody();
  for (const row of rows) {
    const tr = body.insertRow();
    row.forEach((value, i) => {
      const cell = i === 0 ? document.createElement("th") : document.createElement("td");
      if (i === 0) cell.scope = "row";
      cell.textContent = value;
      tr.append(cell);
    });
  }
  details.append(summary, table);
  return details;
}

function kpiTile(label, value, detail, extraClass = "") {
  const tile = document.createElement("div");
  tile.className = extraClass ? `report-kpi ${extraClass}` : "report-kpi";
  tile.append(note(label, "report-kpi__label"), note(value, "report-kpi__value"), note(detail, "report-kpi__detail"));
  return tile;
}

function share(part, total) {
  return total > 0 ? `${Math.round((part / total) * 100)}%` : "0%";
}

/** "2026-11-19" (a store date) -> Date at local midnight, so formatting never shifts it a day. */
function storeDate(iso) {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(y, m - 1, d);
}

function shortDate(iso) {
  return storeDate(iso).toLocaleDateString(undefined, { month: "short", day: "numeric" });
}

function longDate(iso) {
  return storeDate(iso).toLocaleDateString(undefined, { weekday: "short", month: "short", day: "numeric", year: "numeric" });
}

function longDateNoWeekday(iso) {
  return storeDate(iso).toLocaleDateString(undefined, { month: "short", day: "numeric", year: "numeric" });
}

function time(date) {
  return date ? date.toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit", second: "2-digit" }) : "never";
}

function actionButton(text, action, className) {
  const el = document.createElement("button");
  el.type = "button";
  el.dataset.action = action;
  el.className = className;
  el.textContent = text;
  return el;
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
