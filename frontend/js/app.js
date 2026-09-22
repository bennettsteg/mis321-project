const API_BASE = "http://localhost:5215/api";

const els = {
  grid: document.getElementById("product-grid"),
  category: document.getElementById("category-filter"),
  minPrice: document.getElementById("min-price-filter"),
  maxPrice: document.getElementById("max-price-filter"),
  inStock: document.getElementById("in-stock-filter"),
  reset: document.getElementById("reset-filters"),
};

function currentFilters() {
  const params = new URLSearchParams();
  if (els.category.value) params.set("categoryId", els.category.value);
  if (els.minPrice.value) params.set("minPrice", els.minPrice.value);
  if (els.maxPrice.value) params.set("maxPrice", els.maxPrice.value);
  if (els.inStock.checked) params.set("inStockOnly", "true");
  return params;
}

async function loadCategories() {
  const response = await fetch(`${API_BASE}/products/categories`);
  if (!response.ok) return;
  const categories = await response.json();
  for (const category of categories) {
    const option = document.createElement("option");
    option.value = category.id;
    option.textContent = category.name;
    els.category.appendChild(option);
  }
}

function renderProducts(products) {
  els.grid.innerHTML = "";

  if (products.length === 0) {
    els.grid.innerHTML = `<p class="catalog__empty">No products match those filters.</p>`;
    return;
  }

  for (const product of products) {
    const card = document.createElement("article");
    card.className = "product-card" + (product.inStock ? "" : " product-card--out-of-stock");
    card.innerHTML = `
      <div class="product-card__image-placeholder"></div>
      <span class="product-card__category">${escapeHtml(product.categoryName)}</span>
      <span class="product-card__name">${escapeHtml(product.name)}</span>
      <span class="product-card__price">$${product.price.toFixed(2)}</span>
      <span class="product-card__aisle">${escapeHtml(product.aisle)}</span>
      ${product.inStock ? "" : `<span class="product-card__stock-badge">Out of stock</span>`}
    `;
    els.grid.appendChild(card);
  }
}

function escapeHtml(value) {
  const div = document.createElement("div");
  div.textContent = value;
  return div.innerHTML;
}

async function loadProducts() {
  els.grid.innerHTML = `<p class="catalog__empty">Loading products…</p>`;
  try {
    const response = await fetch(`${API_BASE}/products?${currentFilters().toString()}`);
    if (!response.ok) throw new Error(`Request failed: ${response.status}`);
    const products = await response.json();
    renderProducts(products);
  } catch (err) {
    els.grid.innerHTML = `<p class="catalog__error">Couldn't load products. Is the API running at ${API_BASE}?</p>`;
    console.error(err);
  }
}

function resetFilters() {
  els.category.value = "";
  els.minPrice.value = "";
  els.maxPrice.value = "";
  els.inStock.checked = false;
  loadProducts();
}

[els.category, els.minPrice, els.maxPrice, els.inStock].forEach((el) =>
  el.addEventListener("change", loadProducts)
);
els.reset.addEventListener("click", resetFilters);

loadCategories();
loadProducts();
