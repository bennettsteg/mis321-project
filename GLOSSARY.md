# Craft Store Website

A full-stack retail website for a craft store: a public storefront for customer browsing/purchasing, an internal point-of-sale and inventory system for staff, and an AI chat assistant.

## Language

**Storefront**:
The public-facing part of the site where customers browse the catalog, filter products, and check out.
_Avoid_: Shop, site (when meaning specifically the customer-facing part)

**Product**:
An item the craft store sells, with a price and a category, shown in the storefront catalog.
_Avoid_: Item (when referring to the catalog entry itself, as opposed to a line within a Cart or Order)

**Category**:
A grouping used to organize and filter Products in the storefront (e.g. "Yarn", "Paint").

**Product Image**:
A picture of a Product. A Product has one or more, shown together as its gallery on the Product Detail Page.

**Primary Image**:
The one Product Image designated as a Product's main display picture. Shown on Product cards and as the first picture of the gallery. Every Product is expected to have exactly one.

**Featured Product**:
A Product flagged for highlighting on the Landing Page.

**Landing Page**:
The Storefront's home page and the first thing a visitor sees: an overview of the store with Categories and Featured Products to start browsing from.

**Search Results Page**:
The Storefront page a visitor reaches by searching for a Product from the top bar. A filterable, sortable, paginated grid of matching Products. Also the page that lists a whole Category or the full catalog when no search text is given.
_Avoid_: Catalog page, shop page

**Product Detail Page**:
The Storefront page for a single Product: its images, description, price, stock status, Aisle, and Add to cart.
_Avoid_: Item page

**Cart**:
A customer's in-progress selection of Products, held before Checkout. Belongs to a Guest or a Customer, and a Guest's Cart is merged into their Customer Cart on login.

**Checkout**:
The process of turning a Cart into a completed purchase. Currently a demo flow with no real payment processing — no payment gateway is charged.
_Avoid_: Purchase (as a verb for this flow)

**Point of Sale (POS)**:
The staff-facing tool for recording an in-person sale at checkout, using manually-entered tender (e.g. staff marks "Cash" or "Card") rather than a real payment gateway.
_Avoid_: Register, terminal

**AI Chat Assistant**:
A small chat icon on the edge of the storefront that opens a chat panel. The backend proxies chat requests to an AI model — currently a local Ollama instance, with a planned future swap to a hosted API-key-based model.
_Avoid_: Chatbot, AI agent

**Inventory Reporting**:
Staff-facing reporting on stock levels. Scope not yet finalized.

**Order**:
A completed purchase, created either through storefront Checkout or through POS. Carries a Channel. Carries a Status: Placed, or Returned once its items have come back. A Customer sees their Orders (and which were returned) on the Orders & Returns page; a Guest finds one by its Order Confirmation Code.
_Avoid_: Transaction, sale, POS transaction (as a separate concept from Order)

**Channel**:
Where an Order originated — Online (via storefront Checkout) or In-Store (via POS). Distinguishes the two without splitting them into separate entities.

**Aisle**:
The physical in-store location of a Product (e.g. "Aisle 5"), used by the AI Chat Assistant to answer "where do I find X" questions.

**Low Stock**:
A Product with 5 or fewer units on hand but more than zero; zero is out of stock. One store-wide threshold for every Product (no per-Product reorder levels), shared by the Products page highlight and Reporting.

**Reorder**:
A Manager's request to restock a Product by a quantity, made from the Products page. Pending until marked Received (the quantity is added to stock) or Cancelled (stock untouched). A Product has at most one Pending Reorder. There are no suppliers or purchase orders behind it.
_Avoid_: Purchase order, restock order

**Order Confirmation Code**:
The identifier given to a guest customer at storefront Checkout, used to look up an Order's status later (including via the AI Chat Assistant). The sole lookup key for guest order status — no email or account needed.

**Customer**:
A storefront visitor with a registered account (name + email + password), distinct from a Guest. The name is required at registration and is shown in the storefront top bar after login in place of the email. Logging in is optional — Checkout does not require an account.
_Avoid_: User (as the generic term — see Staff)

**Guest**:
A storefront visitor with no account, identified only by the token that links them to their Cart. The default state for any storefront visitor; becoming a Customer is opt-in.

**Staff**:
An employee with a login to the Staff Portal. Has a Role.
_Avoid_: Employee, user, admin (as the generic term)

**Staff Portal**:
The staff-only, login-gated area where Staff run POS and Inventory Reporting. Separate from the Storefront and not visible to Customers or Guests.
_Avoid_: Admin panel, dashboard

**Role**:
A Staff member's permission level: Cashier (can run POS) or Manager (can run POS and view Inventory Reporting).
