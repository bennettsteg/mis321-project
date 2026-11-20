// Reporting screen (Manager only): KPI tiles, sales charts and the inventory section, refreshed about every 30
// seconds while visible.
//
// Stored data (one copy, in state.screenData.reporting):
//   days          the sales range: 7, 30 or 90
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

export const POLL_INTERVAL_MS = 30_000;
export const DAY_RANGES = [7, 30, 90];

const money = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });
const wholeMoney = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD", maximumFractionDigits: 0 });
const count = new Intl.NumberFormat("en-US");
const CHANNEL_LABELS = { Online: "Online", InStore: "In-Store" };

// Polling and chart state lives outside the stored data: it is about this browser tab, not about the numbers.
const poller = { ctx: null, timer: null, requestId: 0 };
let charts = [];

export const reportingScreen = {
  id: "reporting",
  title: "Reporting",
  roles: ["Manager"],
  initialData: () => ({ days: 30, status: "idle", kpis: null, sales: null, inventory: null, lastUpdated: null, failedAt: null }),

  load(ctx) {
    poller.ctx = ctx;
    document.addEventListener("visibilitychange", onVisibilityChange);
    return refreshNow();
  },

  leave() {
    stopTimer();
    document.removeEventListener("visibilitychange", onVisibilityChange);
    poller.ctx = null;
    poller.requestId++;   // ignore any response still in flight
    destroyCharts();
  },

  render(container, data) {
    destroyCharts();
    const title = heading("h1", "Reporting");

    if (data.status === "idle" || data.status === "loading") {
      container.replaceChildren(title, note("Loading reports...", "report-note"));
      return;
    }
    if (data.status === "error") {
      container.replaceChildren(
        title,
        note("The reports could not be loaded.", "report-note report-note--error"),
        actionButton("Try again", "refresh-reports", "report-button"));
      return;
    }

    const specs = [];
    const body = document.createElement("div");
    body.className = data.failedAt ? "report-body report-body--stale" : "report-body";
    body.append(renderKpis(data), renderSales(data, specs), renderInventory(data, specs));

    container.replaceChildren(title, renderStatus(data), body);
    requestAnimationFrame(() => mountCharts(specs));
  },

  actions: {
    "set-days": ({ data, target }) => {
      const days = Number(target.dataset.days);
      if (!DAY_RANGES.includes(days) || days === data.days) return;
      data.days = days;
      return refreshNow();
    },
    "refresh-reports": () => refreshNow()
  }
};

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

/** Fetches every report once, then schedules the next refresh. A slower, older response never overwrites a newer one. */
async function refreshNow() {
  const ctx = poller.ctx;
  if (!ctx) return;
  const { data, api, refresh } = ctx;
  const requestId = ++poller.requestId;
  stopTimer();

  if (!data.kpis) {
    data.status = "loading";
    refresh();
  }

  try {
    const [kpis, sales, inventory] = await Promise.all([api.getKpis(), api.getSales(data.days), api.getInventory()]);
    if (requestId !== poller.requestId) return;
    Object.assign(data, { kpis, sales, inventory, status: "ready", lastUpdated: new Date(), failedAt: null });
  } catch (err) {
    if (requestId !== poller.requestId) return;
    console.error(err);
    if (data.kpis) {
      data.failedAt = new Date();   // keep the old numbers, but say plainly they are old
    } else {
      data.status = "error";
    }
  }
  refresh();
  scheduleNext();
}

// ---- sections ----

function renderStatus(data) {
  const bar = document.createElement("div");
  bar.className = "report-status";

  const ranges = document.createElement("div");
  ranges.className = "report-ranges";
  ranges.setAttribute("role", "group");
  ranges.setAttribute("aria-label", "Sales range");
  for (const days of DAY_RANGES) {
    const b = actionButton(`${days} days`, "set-days", "report-range");
    b.dataset.days = String(days);
    b.setAttribute("aria-pressed", String(days === data.days));
    ranges.append(b);
  }

  const status = document.createElement("p");
  status.className = "report-updated";
  status.setAttribute("aria-live", "polite");
  status.textContent = `Updated ${time(data.lastUpdated)} · refreshes every 30 seconds while this tab is open`;

  bar.append(ranges, status);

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
    kpiTile("Revenue today", money.format(kpis.revenueToday), "Merchandise sales so far today"),
    kpiTile("Orders today", count.format(kpis.ordersToday), "Online and In-Store"),
    kpiTile(`Average order value · ${sales.days} days`, money.format(sales.totals.averageOrderValue),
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
    heading("h2", "Inventory · right now"),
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
    heading("h2", `Sales · last ${sales.days} days`),
    note(`${longDate(sales.from)} – ${longDate(sales.to)}. Revenue is merchandise sales before tax and shipping; ` +
      "returned orders are left out.", "report-section__note"));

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
