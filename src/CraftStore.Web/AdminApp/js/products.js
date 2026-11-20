// Products screen (Manager only): find a Product by name or Category, see stock (read-only, Low Stock highlighted),
// and edit its descriptive fields. No create, delete or stock editing.
//
// Stored data (one copy, in state.screenData.products):
//   status      "idle" | "loading" | "ready" | "error"
//   products    [AdminProductDto] as last loaded (each carries the `version` it was loaded at)
//   categories  [{ id, name }]
//   threshold   the store-wide Low Stock threshold
//   search      the name filter text;  categoryId  the Category filter ("" = all)
//   editing     null | { id, version, form: { name, description, brand, price, categoryId, aisle, featured },
//                        status: "editing" | "saving" | "conflict", errors: { field: message }, message }
//   notice      a one-line confirmation after a save, or null
//
// Filtering happens here, over the loaded list (about a hundred Products), so typing never waits on the server.

const money = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });
const LEVEL_LABELS = { Low: "Low stock", Out: "Out of stock" };

export const productsScreen = {
  id: "products",
  title: "Products",
  roles: ["Manager"],
  initialData: () => ({
    status: "idle",
    products: [],
    categories: [],
    threshold: 0,
    search: "",
    categoryId: "",
    editing: null,
    notice: null,
    error: null
  }),

  async load({ data, api, refresh }) {
    if (data.status === "loading" || data.status === "ready") return;
    await reload(data, api, refresh);
  },

  render(container, data) {
    const title = heading("h1", "Products");

    if (data.status === "idle" || data.status === "loading") {
      container.replaceChildren(title, note("Loading Products...", "products-note"));
      return;
    }
    if (data.status === "error") {
      container.replaceChildren(title, note(data.error, "products-note products-note--error"), button("Try again", "reload-products"));
      return;
    }

    const children = [title];
    if (data.notice) children.push(note(data.notice, "products-notice"));
    if (data.editing) children.push(renderEditor(data));
    children.push(renderToolbar(data), renderTable(data));
    container.replaceChildren(...children);
  },

  actions: {
    "filter-search": ({ data, target, refresh }) => {
      data.search = target.value;
      refresh();
    },
    "filter-category": ({ data, target, refresh }) => {
      data.categoryId = target.value;
      refresh();
    },
    "edit-product": ({ data, target, refresh }) => {
      const product = data.products.find((p) => String(p.id) === target.dataset.id);
      if (!product) return;
      data.editing = {
        id: product.id,
        version: product.version,
        form: {
          name: product.name,
          description: product.description,
          brand: product.brand,
          price: product.price.toFixed(2),
          categoryId: String(product.categoryId),
          aisle: product.aisle,
          featured: product.featured
        },
        status: "editing",
        errors: {},
        message: null
      };
      data.notice = null;
      refresh();
      document.getElementById("edit-name")?.focus();
    },
    // Keeps typed values in the stored copy, so a re-render (e.g. filtering the list) never wipes the form.
    "edit-field": ({ data, target }) => {
      if (!data.editing) return;
      data.editing.form[target.name] = target.type === "checkbox" ? target.checked : target.value;
    },
    "cancel-edit": ({ data, refresh }) => {
      data.editing = null;
      refresh();
    },
    "reload-products": ({ data, api, refresh }) => reload(data, api, refresh),
    "save-product": ({ data, api, refresh }) => save(data, api, refresh)
  }
};

async function reload(data, api, refresh) {
  data.status = "loading";
  data.editing = null;
  data.notice = null;
  refresh();
  try {
    const result = await api.getProducts();
    data.products = result.products;
    data.categories = result.categories;
    data.threshold = result.lowStockThreshold;
    data.status = "ready";
  } catch (err) {
    data.status = "error";
    data.error = err.status === 403
      ? "Only Managers can manage Products."
      : "The Products could not be loaded.";
    console.error(err);
  }
  refresh();
}

async function save(data, api, refresh) {
  const editing = data.editing;
  if (!editing || editing.status === "saving") return;

  const form = editing.form;
  const price = Number.parseFloat(form.price);
  editing.status = "saving";
  editing.errors = {};
  editing.message = null;
  refresh();

  try {
    const saved = await api.updateProduct(editing.id, {
      name: form.name,
      description: form.description,
      brand: form.brand,
      price: Number.isFinite(price) ? price : null,
      categoryId: form.categoryId ? Number(form.categoryId) : null,
      aisle: form.aisle,
      featured: form.featured,
      version: editing.version
    });
    data.products = data.products.map((p) => (p.id === saved.id ? saved : p));
    data.editing = null;
    data.notice = `Saved "${saved.name}".`;
  } catch (err) {
    if (err.status === 400 && err.body?.errors) {
      editing.status = "editing";
      editing.errors = fieldErrors(err.body.errors);
      editing.message = "Fix the highlighted fields, then save again.";
    } else if (err.status === 409) {
      editing.status = "conflict";
      editing.message = err.message;
    } else {
      editing.status = "editing";
      editing.message = "The Product could not be saved. Try again.";
      console.error(err);
    }
  }
  refresh();
}

/** Server validation errors are keyed "Name", "Price", "$.price" etc.; the form's fields are camelCase. */
function fieldErrors(errors) {
  const result = {};
  for (const [key, messages] of Object.entries(errors)) {
    const field = key.replace(/^\$\./, "");
    const camel = field.charAt(0).toLowerCase() + field.slice(1);
    result[camel] = Array.isArray(messages) ? messages[0] : String(messages);
  }
  return result;
}

function visibleProducts(data) {
  const search = data.search.trim().toLowerCase();
  return data.products.filter((p) =>
    (!data.categoryId || String(p.categoryId) === data.categoryId) &&
    (!search || p.name.toLowerCase().includes(search) || p.categoryName.toLowerCase().includes(search)));
}

function renderToolbar(data) {
  const bar = document.createElement("div");
  bar.className = "products-toolbar";

  const searchField = field("products-search", "Search by name or Category", () => {
    const input = document.createElement("input");
    input.type = "search";
    input.value = data.search;
    input.placeholder = "e.g. acrylic, Paint";
    input.dataset.inputAction = "filter-search";
    return input;
  });

  const categoryField = field("products-category", "Category", () =>
    select([{ value: "", label: "All Categories" }, ...data.categories.map((c) => ({ value: String(c.id), label: c.name }))],
      data.categoryId, "filter-category"));

  const shown = visibleProducts(data).length;
  const count = note(`${shown} of ${data.products.length} Products · Low Stock is ${data.threshold} or fewer`, "products-count");

  bar.append(searchField, categoryField, count);
  return bar;
}

function renderTable(data) {
  const products = visibleProducts(data);
  if (products.length === 0) {
    return note("No Products match those filters.", "products-note");
  }

  const wrapper = document.createElement("div");
  wrapper.className = "products-table-wrap";

  const table = document.createElement("table");
  table.className = "products-table";
  const head = table.createTHead().insertRow();
  for (const text of ["Name", "Category", "Brand", "Aisle", "Price", "Stock", "Featured", ""]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = text;
    head.append(th);
  }

  const body = table.createTBody();
  for (const p of products) {
    const row = body.insertRow();
    if (p.stockLevel !== "InStock") row.className = `products-row--${p.stockLevel.toLowerCase()}`;
    if (data.editing?.id === p.id) row.classList.add("products-row--editing");

    row.insertCell().textContent = p.name;
    row.insertCell().textContent = p.categoryName;
    row.insertCell().textContent = p.brand;
    row.insertCell().textContent = p.aisle;
    row.insertCell().textContent = money.format(p.price);

    const stock = row.insertCell();
    stock.className = "products-table__stock";
    stock.append(String(p.stockQuantity));
    if (LEVEL_LABELS[p.stockLevel]) {
      stock.append(" ", badge(LEVEL_LABELS[p.stockLevel], `stock-badge stock-badge--${p.stockLevel.toLowerCase()}`));
    }

    row.insertCell().textContent = p.featured ? "Yes" : "";

    const actions = row.insertCell();
    const edit = button("Edit", "edit-product", "products-table__edit");
    edit.dataset.id = String(p.id);
    edit.setAttribute("aria-label", `Edit ${p.name}`);
    edit.disabled = data.editing?.status === "saving";
    actions.append(edit);
  }

  wrapper.append(table);
  return wrapper;
}

function renderEditor(data) {
  const editing = data.editing;
  const product = data.products.find((p) => p.id === editing.id);
  const form = editing.form;

  const section = document.createElement("section");
  section.className = "product-editor";
  section.setAttribute("aria-label", "Edit Product");

  const el = document.createElement("form");
  el.dataset.action = "save-product";
  el.noValidate = true;

  const textInput = (name, type = "text") => () => {
    const input = document.createElement("input");
    input.type = type;
    input.name = name;
    input.value = form[name];
    input.dataset.inputAction = "edit-field";
    if (type === "number") {
      input.step = "0.01";
      input.min = "0.01";
      input.inputMode = "decimal";
    }
    return input;
  };

  const grid = document.createElement("div");
  grid.className = "product-editor__grid";
  grid.append(
    field("edit-name", "Name", textInput("name"), editing.errors.name, "product-editor__wide"),
    field("edit-brand", "Brand", textInput("brand"), editing.errors.brand),
    field("edit-price", "Price ($)", textInput("price", "number"), editing.errors.price),
    field("edit-category", "Category", () => {
      const s = select(data.categories.map((c) => ({ value: String(c.id), label: c.name })), form.categoryId, "edit-field");
      s.name = "categoryId";
      return s;
    }, editing.errors.categoryId),
    field("edit-aisle", "Aisle", textInput("aisle"), editing.errors.aisle),
    field("edit-description", "Description", () => {
      const area = document.createElement("textarea");
      area.name = "description";
      area.rows = 4;
      area.value = form.description;
      area.dataset.inputAction = "edit-field";
      return area;
    }, editing.errors.description, "product-editor__wide")
  );

  const featured = document.createElement("label");
  featured.className = "product-editor__check";
  const box = document.createElement("input");
  box.type = "checkbox";
  box.id = "edit-featured";
  box.name = "featured";
  box.checked = form.featured;
  box.dataset.inputAction = "edit-field";
  featured.append(box, " Featured on the Landing Page");

  const stock = note(
    `Stock: ${product ? product.stockQuantity : "?"} units. Stock changes only through sales and Reorders, so it can't be edited here.`,
    "product-editor__stock");

  const buttons = document.createElement("div");
  buttons.className = "product-editor__buttons";
  if (editing.status === "conflict") {
    buttons.append(button("Reload Products", "reload-products", "product-editor__primary"), button("Cancel", "cancel-edit"));
  } else {
    const submit = document.createElement("button");
    submit.type = "submit";
    submit.className = "product-editor__primary";
    submit.textContent = editing.status === "saving" ? "Saving..." : "Save changes";
    submit.disabled = editing.status === "saving";
    buttons.append(submit, button("Cancel", "cancel-edit"));
  }

  const message = editing.message
    ? note(editing.message, editing.status === "conflict" ? "product-editor__message product-editor__message--conflict" : "product-editor__message products-note--error")
    : null;
  if (message) message.setAttribute("role", "alert");

  el.append(grid, featured, stock, ...(message ? [message] : []), buttons);
  section.append(heading("h2", `Edit ${product ? product.name : "Product"}`), el);
  return section;
}

// ---- small DOM helpers ----

function field(id, labelText, makeControl, error, extraClass) {
  const wrapper = document.createElement("div");
  wrapper.className = extraClass ? `form-field ${extraClass}` : "form-field";

  const label = document.createElement("label");
  label.htmlFor = id;
  label.textContent = labelText;

  const control = makeControl();
  control.id = id;
  wrapper.append(label, control);

  if (error) {
    control.setAttribute("aria-invalid", "true");
    control.setAttribute("aria-describedby", `${id}-error`);
    const message = note(error, "form-field__error");
    message.id = `${id}-error`;
    wrapper.append(message);
  }
  return wrapper;
}

function select(options, value, inputAction) {
  const el = document.createElement("select");
  for (const option of options) {
    const opt = document.createElement("option");
    opt.value = option.value;
    opt.textContent = option.label;
    el.append(opt);
  }
  el.value = value;
  el.dataset.inputAction = inputAction;
  return el;
}

function button(text, action, className) {
  const el = document.createElement("button");
  el.type = "button";
  el.dataset.action = action;
  el.textContent = text;
  el.className = className || "product-editor__secondary";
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

function badge(text, className) {
  const el = document.createElement("span");
  el.className = className;
  el.textContent = text;
  return el;
}
