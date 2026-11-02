---
version: beta
name: Modern-Retail-Craft-Store
description: A welcoming, utility-first retail storefront combining the clear shopping patterns of a large online marketplace with the warm, colorful personality of a craft and hobby store. The interface prioritizes product discovery, search, category browsing, promotions, pricing, and purchase confidence. Warm neutrals form the foundation; deep teal and a clear mid-blue share the core UI palette (teal for purchase actions, blue for navigation, links, selection, and information), with craft-inspired orange and occasional seasonal colors providing promotional personality.

colors:
  primary: "#176B63"
  primary-hover: "#12584F"
  primary-active: "#0E4942"
  primary-soft: "#E7F2EF"
  primary-on-dark: "#A9D8CF"
  blue: "#2A6FB0"
  blue-hover: "#215A91"
  blue-active: "#1A4A78"
  blue-soft: "#E6F0FA"
  blue-on-dark: "#A8CDEE"
  secondary: "#E87532"
  secondary-hover: "#D96325"
  secondary-soft: "#FFF0E6"
  accent-gold: "#F2C14E"
  accent-lilac: "#8C78B8"
  accent-pink: "#D96B83"
  ink: "#252A28"
  body: "#414946"
  body-muted: "#68716D"
  body-subtle: "#87908B"
  body-on-dark: "#FFFFFF"
  canvas: "#FFFFFF"
  canvas-warm: "#F7F5F0"
  canvas-soft: "#F1EEE7"
  surface: "#FFFFFF"
  surface-raised: "#FFFFFF"
  surface-dark: "#1F3B4D"
  surface-promo: "#FCE9D9"
  surface-green: "#E8F1EC"
  surface-blue: "#E3EEF8"
  surface-yellow: "#FFF4D5"
  border: "#DEDCD5"
  border-strong: "#BDBBB3"
  divider: "#ECEAE4"
  success: "#287A48"
  success-soft: "#E8F4EB"
  warning: "#A96812"
  warning-soft: "#FFF3D9"
  error: "#B83B32"
  error-soft: "#FCEBE9"
  info: "#2A6FB0"
  info-soft: "#E6F0FA"
  focus: "#2F8FD8"
  on-primary: "#FFFFFF"
  on-blue: "#FFFFFF"
  on-secondary: "#FFFFFF"
  on-dark: "#FFFFFF"

typography:
  hero-display:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 44px
    fontWeight: 700
    lineHeight: 1.08
    letterSpacing: -0.8px
  display-lg:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 34px
    fontWeight: 700
    lineHeight: 1.15
    letterSpacing: -0.5px
  display-md:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 26px
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: -0.25px
  section-title:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 22px
    fontWeight: 700
    lineHeight: 1.25
    letterSpacing: -0.15px
  card-title:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 16px
    fontWeight: 600
    lineHeight: 1.35
    letterSpacing: 0
  lead:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 19px
    fontWeight: 400
    lineHeight: 1.5
    letterSpacing: 0
  body-strong:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 15px
    fontWeight: 600
    lineHeight: 1.45
    letterSpacing: 0
  body:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 15px
    fontWeight: 400
    lineHeight: 1.55
    letterSpacing: 0
  body-small:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 14px
    fontWeight: 400
    lineHeight: 1.45
    letterSpacing: 0
  caption:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 12px
    fontWeight: 400
    lineHeight: 1.4
    letterSpacing: 0
  caption-strong:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 12px
    fontWeight: 700
    lineHeight: 1.35
    letterSpacing: 0.1px
  price:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 19px
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: -0.2px
  price-large:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 28px
    fontWeight: 700
    lineHeight: 1.15
    letterSpacing: -0.4px
  button:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 14px
    fontWeight: 600
    lineHeight: 1.2
    letterSpacing: 0
  nav-link:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 13px
    fontWeight: 500
    lineHeight: 1.3
    letterSpacing: 0
  fine-print:
    fontFamily: "Inter, Arial, sans-serif"
    fontSize: 11px
    fontWeight: 400
    lineHeight: 1.4
    letterSpacing: 0

rounded:
  none: 0px
  xs: 3px
  sm: 5px
  md: 8px
  lg: 12px
  xl: 16px
  pill: 9999px
  full: 9999px

spacing:
  xxs: 4px
  xs: 8px
  sm: 12px
  md: 16px
  lg: 24px
  xl: 32px
  xxl: 48px
  section: 56px
  page: 64px

components:
  announcement-bar:
    backgroundColor: "{colors.surface-dark}"
    textColor: "{colors.body-on-dark}"
    typography: "{typography.caption-strong}"
    padding: 8px 16px
  top-bar:
    backgroundColor: "{colors.surface-dark}"
    textColor: "{colors.body-on-dark}"
    typography: "{typography.nav-link}"
    padding: 14px 24px
  search-input:
    backgroundColor: "{colors.canvas}"
    textColor: "{colors.ink}"
    typography: "{typography.body}"
    rounded: "{rounded.md}"
    padding: 11px 14px
    height: 44px
  search-submit:
    backgroundColor: "{colors.accent-gold}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    size: 44px
  category-strip:
    backgroundColor: "{colors.canvas}"
    textColor: "{colors.ink}"
    typography: "{typography.nav-link}"
    padding: 12px 24px
  category-strip-active:
    backgroundColor: "{colors.blue-soft}"
    textColor: "{colors.blue}"
    typography: "{typography.nav-link}"
    rounded: "{rounded.md}"
  link:
    textColor: "{colors.blue}"
    typography: "{typography.body}"
  link-hover:
    textColor: "{colors.blue-hover}"
  button-primary:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.on-primary}"
    typography: "{typography.button}"
    rounded: "{rounded.md}"
    padding: 12px 20px
  button-primary-hover:
    backgroundColor: "{colors.primary-hover}"
    textColor: "{colors.on-primary}"
    rounded: "{rounded.md}"
  button-blue:
    backgroundColor: "{colors.blue}"
    textColor: "{colors.on-blue}"
    typography: "{typography.button}"
    rounded: "{rounded.md}"
    padding: 12px 20px
  button-blue-hover:
    backgroundColor: "{colors.blue-hover}"
    textColor: "{colors.on-blue}"
    rounded: "{rounded.md}"
  button-secondary:
    backgroundColor: "{colors.secondary}"
    textColor: "{colors.on-secondary}"
    typography: "{typography.button}"
    rounded: "{rounded.md}"
    padding: 12px 20px
  button-outline:
    backgroundColor: "{colors.canvas}"
    textColor: "{colors.blue}"
    typography: "{typography.button}"
    rounded: "{rounded.md}"
    padding: 11px 19px
  button-quiet:
    backgroundColor: "{colors.blue-soft}"
    textColor: "{colors.blue}"
    typography: "{typography.button}"
    rounded: "{rounded.md}"
    padding: 9px 14px
  button-icon:
    backgroundColor: "{colors.canvas}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    size: 40px
  hero-promo:
    backgroundColor: "{colors.surface-promo}"
    textColor: "{colors.ink}"
    rounded: "{rounded.lg}"
    padding: 40px
  hero-promo-blue:
    backgroundColor: "{colors.surface-blue}"
    textColor: "{colors.ink}"
    rounded: "{rounded.lg}"
    padding: 40px
  category-card:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: 12px
  product-card:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: 12px
  product-card-image:
    backgroundColor: "{colors.canvas-warm}"
    rounded: "{rounded.sm}"
    aspectRatio: "1 / 1"
  product-card-image-placeholder:
    backgroundColor: "{colors.canvas-warm}"
    rounded: "{rounded.sm}"
    aspectRatio: "1 / 1"
  product-badge:
    backgroundColor: "{colors.secondary}"
    textColor: "{colors.on-secondary}"
    rounded: "{rounded.xs}"
    padding: 4px 7px
  product-badge-new:
    backgroundColor: "{colors.blue}"
    textColor: "{colors.on-blue}"
    rounded: "{rounded.xs}"
    padding: 4px 7px
  info-banner:
    backgroundColor: "{colors.info-soft}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: 12px 16px
  filter-sidebar:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: "{spacing.lg}"
  filter-control:
    backgroundColor: "{colors.canvas}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: 10px 12px
  filter-control-selected:
    backgroundColor: "{colors.blue-soft}"
    textColor: "{colors.blue}"
    rounded: "{rounded.md}"
    padding: 10px 12px
  product-gallery-main:
    backgroundColor: "{colors.canvas-warm}"
    rounded: "{rounded.md}"
    aspectRatio: "1 / 1"
  product-gallery-thumb:
    backgroundColor: "{colors.canvas-warm}"
    rounded: "{rounded.sm}"
    aspectRatio: "1 / 1"
  buy-box:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: "{spacing.lg}"
  store-utility-card:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.md}"
    padding: "{spacing.lg}"
  featured-products-band:
    backgroundColor: "{colors.canvas-warm}"
    textColor: "{colors.ink}"
    padding: "{spacing.section}"
  chat-invite-tile:
    backgroundColor: "{colors.surface-blue}"
    textColor: "{colors.ink}"
    rounded: "{rounded.lg}"
    padding: "{spacing.section}"
  pagination-link:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.blue}"
    rounded: "{rounded.md}"
    height: 40px
  pagination-link-active:
    backgroundColor: "{colors.blue}"
    textColor: "{colors.on-blue}"
    rounded: "{rounded.md}"
  footer:
    backgroundColor: "{colors.surface-dark}"
    textColor: "{colors.body-on-dark}"
    padding: 48px 32px
---

## Overview

This design system describes a **modern retail and craft-store storefront**. It combines the familiar shopping efficiency of a large marketplace with the approachable, creative personality of a specialty craft retailer. The site should feel easy to browse, easy to search, and comfortable to shop—not like a luxury product launch or a minimalist technology landing page.

The interface is organized around shopping tasks: discovering departments, finding products, comparing prices, checking availability, and adding items to a cart. Navigation and product information are visible and practical. Promotions and editorial imagery add personality, but never make basic shopping actions difficult to find.

### Key characteristics

- **Retail-first information hierarchy:** search, categories, offers, products, prices, availability, and cart actions are prominent.
- **Warm, approachable visual identity:** off-white backgrounds, deep teal, a clear mid-blue, craft orange, and occasional soft seasonal colors.
- **Teal and blue as a working pair:** teal marks purchase and commitment actions; blue marks navigation, links, selection, and information. Together they give the interface a fresh, trustworthy base that the warm neutrals and orange promotions play against.
- **Useful density:** show enough products and information to make browsing efficient without making the interface cramped.
- **Consistent product cards:** image, product name, price, optional rating or availability, and a clear action.
- **Promotional storytelling:** seasonal campaigns, project inspiration, featured collections, and category spotlights.
- **Clear navigation:** a strong header, a visible search field, a category row, and predictable page structure.
- **Practical UI over spectacle:** avoid oversized full-screen product tiles, excessive whitespace, and decorative effects that push shopping content below the fold.

The design should feel closer to a well-organized retail catalog than a luxury brand campaign. Use Amazon as a reference for shopping utility and information architecture; use Michaels as a reference for warmth, color, craft inspiration, and seasonal merchandising. Do not copy either site's exact layouts or branding.

## Colors

### Brand palette

- **Deep Teal** (`{colors.primary}` — #176B63): Purchase and commitment color. Use for Add to cart, Checkout, Continue, and other primary buttons.
- **Craft Blue** (`{colors.blue}` — #2A6FB0): Navigation and selection color. Use for text links, the active category, selected filters, outline and quiet buttons, pagination, the selected gallery thumbnail, "New" badges, and informational messaging. Blue is a common color across the interface and should appear on most pages.
- **Craft Orange** (`{colors.secondary}` — #E87532): Promotional accent for sale messaging, limited-time offers, campaign graphics, and occasional secondary calls to action. Do not use it for every interactive element.
- **Warm Gold** (`{colors.accent-gold}` — #F2C14E): Search submit button, small highlights, offer markers, and cheerful craft-inspired accents.
- **Lilac and Pink** (`{colors.accent-lilac}`, `{colors.accent-pink}`): Optional supporting colors for category artwork, seasonal campaigns, and creative content. Use sparingly and only when relevant to the content.

### Blue family

| Token | Hex | Use |
|---|---|---|
| `{colors.blue}` | #2A6FB0 | Links, selected states, outline buttons, active pagination, "New" badge |
| `{colors.blue-hover}` | #215A91 | Hover state for blue links and buttons |
| `{colors.blue-active}` | #1A4A78 | Pressed state |
| `{colors.blue-soft}` | #E6F0FA | Quiet button fill, selected filter and active category backgrounds, info messages |
| `{colors.surface-blue}` | #E3EEF8 | Chat invitation tile, project/how-to sections, alternate hero backgrounds |
| `{colors.blue-on-dark}` | #A8CDEE | Links and accents on the dark header and footer |
| `{colors.focus}` | #2F8FD8 | Keyboard focus outline (a brighter blue so it stays distinct from selected states) |

### Surfaces

- **White** (`{colors.canvas}`): Main content surface and product-card background.
- **Warm Canvas** (`{colors.canvas-warm}`): Main page background for catalog pages, image placeholders, and alternating content sections.
- **Soft Canvas** (`{colors.canvas-soft}`): Secondary background for subtle grouping and content separation.
- **Deep Slate Blue** (`{colors.surface-dark}` — #1F3B4D): Main header, footer, and selected high-contrast promotional sections. Its blue undertone ties the chrome to the blue and teal accents.
- **Promo Peach** (`{colors.surface-promo}`): Warm promotional hero and campaign background.
- **Soft Blue** (`{colors.surface-blue}`): Project inspiration, assistant invitations, helpful guides, and cool-toned campaign backgrounds.
- **Soft Green** (`{colors.surface-green}`): Sustainability, community, and nature-themed sections.
- **Soft Yellow** (`{colors.surface-yellow}`): Seasonal notices and offer callouts.

### Text and status colors

- Use `{colors.ink}` for headings and primary content.
- Use `{colors.body}` for paragraphs and descriptions.
- Use `{colors.body-muted}` for supporting details, metadata, and secondary labels.
- Use `{colors.body-subtle}` for timestamps or low-priority helper text only.
- Use `{colors.success}`, `{colors.warning}`, `{colors.error}`, and `{colors.info}` for status messaging, paired with their soft background tokens where appropriate. Info uses blue.
- Maintain accessible contrast. Do not place small white text on the gold accent.

### Color usage principles

- Teal buys; blue navigates. Use teal for actions that add to cart or advance checkout, and blue for links, selection, and secondary actions.
- Orange is the promotional color. Do not use it for routine interactive states.
- Do not place a teal button and a blue button of equal weight side by side; pair the primary teal button with a blue outline or quiet button.
- Gold should draw attention to a small number of high-value elements, especially the search submit control.
- Seasonal colors may appear in campaign artwork, but should not change the core UI palette.
- Avoid large areas of pure black. Use the deep slate blue surface instead.
- Avoid gradients as a default UI treatment. A subtle gradient may be used inside a campaign image or promotional artwork, but not as a replacement for clear surface hierarchy.

## Typography

### Font family

Use **Inter** as the primary typeface, with Arial and sans-serif fallbacks. The visual voice should be straightforward, readable, and friendly. Avoid Apple-specific font stacks and exaggerated negative letter spacing.

### Hierarchy

| Token | Size | Weight | Line Height | Use |
|---|---:|---:|---:|---|
| `{typography.hero-display}` | 44px | 700 | 1.08 | Main campaign headline |
| `{typography.display-lg}` | 34px | 700 | 1.15 | Page title or large feature heading |
| `{typography.display-md}` | 26px | 700 | 1.20 | Major section heading |
| `{typography.section-title}` | 22px | 700 | 1.25 | Product shelves and content sections |
| `{typography.card-title}` | 16px | 600 | 1.35 | Product and category names |
| `{typography.lead}` | 19px | 400 | 1.50 | Supporting hero copy |
| `{typography.body-strong}` | 15px | 600 | 1.45 | Labels and emphasized text |
| `{typography.body}` | 15px | 400 | 1.55 | Main body copy |
| `{typography.body-small}` | 14px | 400 | 1.45 | Product descriptions and secondary copy |
| `{typography.caption}` | 12px | 400 | 1.40 | Metadata and helper text |
| `{typography.caption-strong}` | 12px | 700 | 1.35 | Badges and compact labels |
| `{typography.price}` | 19px | 700 | 1.20 | Product-card price |
| `{typography.price-large}` | 28px | 700 | 1.15 | Product detail price |
| `{typography.nav-link}` | 13px | 500 | 1.30 | Navigation |
| `{typography.fine-print}` | 11px | 400 | 1.40 | Legal and fine print |

### Principles

- Use clear, moderately bold headings. Avoid ultra-light display typography.
- Keep product names and prices easy to scan.
- Use consistent price styling across product cards, search results, and detail pages.
- Use sentence case for most headings and navigation. Reserve all caps for short labels or badges.
- Avoid excessive negative letter spacing. Default to neutral tracking.
- Keep body copy between 14px and 16px for comfortable reading while allowing product grids to remain information-dense.
- Use tabular numerals for prices, quantities, and other numeric values where possible.
- Text links use `{colors.blue}` with an underline on hover; links inside body copy keep a persistent underline so they are not distinguished by color alone.

## Layout

### Page structure

Retail pages should use a consistent centered content container with a practical maximum width of approximately 1440px. On wide screens, content should not stretch indefinitely; on smaller screens, it should use the available width with appropriate side padding.

Typical storefront page order:

1. Optional announcement or promotion bar.
2. Main header with logo, search, account, and cart.
3. Category navigation row.
4. Breadcrumbs where relevant.
5. Page-specific hero or title.
6. Main shopping content: category tiles, product shelves, filters, or product details.
7. Supporting content such as project ideas, related products, or helpful links.
8. Footer.

Not every page needs a hero. Search results and product detail pages should prioritize the shopping task over promotional content.

### Spacing system

- Base spacing unit: 4px.
- Use 8px and 12px for compact internal spacing; 16px and 24px for standard component spacing.
- Use 32px–48px between major sections.
- Use `{spacing.section}` for larger campaign or editorial sections, not every catalog section.
- Product grids should have consistent gaps of 16px–20px.
- Avoid excessive empty space above product grids. The first row of useful shopping content should appear early.

### Grid and container

- Main content max width: approximately 1440px.
- Standard page gutters: 24px desktop, 16px tablet, 12px mobile.
- Product grid: 5 columns on wide desktop, 4 on standard desktop, 3 on tablet landscape, 2 on mobile.
- Category tiles: 4–6 columns depending on image and label length.
- Search results: filter sidebar plus flexible product grid on desktop; filters collapse into a compact control or drawer on smaller screens.
- Product detail: gallery and buy box side by side on desktop; stacked on mobile.

### Whitespace philosophy

Use enough whitespace to distinguish sections and make product cards readable, but do not treat empty space as the main design feature. Retail pages should feel active and browsable. Keep banners compact, product shelves close to their headings, and card content grouped logically.

## Elevation, Borders, and Shapes

### Elevation

Use subtle elevation to separate interactive cards from the page, not to make every element float.

| Level | Treatment | Use |
|---|---|---|
| Flat | No shadow; surface color only | Page sections, header, footer |
| Border | 1px solid `{colors.border}` | Product cards, filters, inputs |
| Soft | `0 1px 4px rgba(31, 59, 77, 0.08)` | Cards that need slight separation |
| Raised | `0 4px 14px rgba(31, 59, 77, 0.12)` | Menus, popovers, drawers |
| Focus | 2px `{colors.focus}` outline with 2px offset | Keyboard focus |

Do not apply large shadows to every product card. Prefer a border by default, with a subtle shadow or blue border for hover or elevated states.

### Border radius scale

| Token | Value | Use |
|---|---:|---|
| `{rounded.none}` | 0px | Full-width bands and rectangular campaign areas |
| `{rounded.xs}` | 3px | Small badges |
| `{rounded.sm}` | 5px | Product images and compact controls |
| `{rounded.md}` | 8px | Buttons, inputs, product cards |
| `{rounded.lg}` | 12px | Larger cards and promotional panels |
| `{rounded.xl}` | 16px | Large editorial or campaign panels |
| `{rounded.pill}` | 9999px | Optional status chips and compact tags |

Prefer modest rounding. Avoid making every button, input, and card a full pill.

## Components

### Announcement bar

An optional narrow strip above the main header for shipping messages, seasonal promotions, store announcements, or discount codes.

- Use `{colors.surface-dark}` with white text for general announcements, or `{colors.secondary}` for a time-sensitive promotion.
- Keep the message concise and center-aligned.
- Include a link only when there is a clear destination; on the dark surface, links use `{colors.blue-on-dark}`.
- Do not stack multiple announcement bars.

### Main navigation

**`top-bar`** — The primary shopping header.

- Background: `{colors.surface-dark}`; text: white.
- Desktop layout: logo on the left, wide search field in the center, account and cart actions on the right.
- Search should be the most prominent header control.
- Use a combined search field and submit button. The search field should be rectangular with modest rounding, not a full pill.
- Account and cart labels should remain readable; use icons only when the meaning is obvious or accompanied by accessible labels.
- Keep the header compact enough that it does not dominate the viewport.
- On smaller screens, place the search field on its own full-width row below the logo and utility actions.

### Category navigation

**`category-strip`** — A separate row directly below the main header.

- White background with a subtle bottom border.
- Show the main product categories as readable links.
- Include an "All products" or "Shop all" destination where appropriate.
- Use a horizontal scroll pattern on mobile rather than shrinking labels until they are difficult to tap.
- Active category uses blue text (`{colors.blue}`) with a 2px blue underline or a soft blue background (`{colors.blue-soft}`).
- Category navigation should remain visually distinct from the main header.

### Buttons

**`button-primary`** — Main shopping action, such as Add to cart, Apply filters, or Continue to checkout. Use deep teal with white text, modest rounding, and a clear hover/active state.

**`button-blue`** — Solid blue button for non-purchase primary actions in informational or account contexts, such as Sign in, Find a store, Start a project, or Ask for help. Use at most one solid blue button per view, and never beside the primary teal button at equal weight.

**`button-secondary`** — Promotional or campaign action. Use craft orange sparingly for actions tied to a sale, event, or featured campaign. Do not use orange for routine actions if it would compete with the primary teal action.

**`button-outline`** — Secondary actions such as View details, Compare, or Continue shopping. White background, blue text, and a blue border.

**`button-quiet`** — Low-emphasis actions such as Clear filters, Remove, or View all. Use a soft blue surface (`{colors.blue-soft}`) with blue text, or a plain blue text treatment.

**`button-icon`** — Compact icon action for wishlist, close, menu, or carousel controls. Maintain a 40px minimum target and provide an accessible label.

Buttons should have visible hover, focus, disabled, and active states. Hover and active use the `-hover` and `-active` tokens of the same color family. Avoid applying a dramatic scale animation on press; use a subtle color shift or small opacity change instead.

### Promotional hero

**`hero-promo`** — A campaign or seasonal feature near the top of the landing page.

- Use a warm peach, soft blue (`hero-promo-blue`), soft yellow, green, or photographic background selected to suit the campaign. Use peach for sales and seasonal warmth, and soft blue for everyday, back-to-school, home, and how-to campaigns.
- Layout may be split: headline and CTA on one side, campaign image on the other.
- Use a concise headline, one short supporting paragraph, and one prominent CTA.
- Avoid a full-viewport hero. The product categories and featured products should remain easy to reach.
- Campaign imagery should feel authentic to crafting, making, home projects, and seasonal activities.
- Use a dark overlay only when required for text contrast.

### Category cards

**`category-card`** — A visual entry point into a department or product category.

- Use a category image or illustration, category name, and optional short descriptor.
- Keep image ratios consistent within a row.
- Use white cards with a light border; hover may add a subtle shadow or blue border.
- The entire card may link to the category destination.
- Use a variety of relevant craft imagery, materials, tools, and finished projects.
- Do not force every category into the same bright accent color. Let the imagery provide variety.

### Product cards

**`product-card`** — The primary reusable catalog unit for featured shelves, category pages, and search results.

Recommended content order:

1. Product image.
2. Optional badge such as Sale (orange), New (blue), or Best seller.
3. Product name, allowed to wrap to two or three lines; names are ink-colored and turn blue on hover.
4. Optional rating/review count when reliable data exists.
5. Price, with sale and previous price clearly distinguished where applicable.
6. Stock or fulfillment information when available.
7. Add to cart or a clear product-detail link, depending on the page context.

Use a white surface, a thin neutral border, and `{rounded.md}`. Product images should use a consistent square ratio and a warm neutral placeholder background. Cards in the same row should align consistently even when names wrap to different lengths.

Do not invent ratings, stock status, discounts, or review counts. Hide optional metadata when it is not available.

### Badges

- **`product-badge`** — Orange, for Sale and limited-time offers.
- **`product-badge-new`** — Blue, for New and Featured.
- Keep badge text short and in `{typography.caption-strong}`. Never show more than one badge per product card image.

### Product imagery

**`product-card-image`** — Square catalog image with `object-fit: contain` for isolated products on neutral backgrounds, or `cover` for lifestyle and category photography. Use the same image treatment consistently within a product shelf.

**`product-card-image-placeholder`** — A neutral warm-gray placeholder with no broken-image icon or misleading product artwork.

Images should be crisp and well-lit. Product images should show the actual item clearly; lifestyle imagery should be reserved for campaign, category, and inspiration sections.

### Featured products band

**`featured-products-band`** — A warm neutral section containing a heading, optional short description, and a row/grid of featured products.

- Keep the heading aligned with the page content container.
- Include a "View all" link (blue) when there is a broader collection.
- Use the standard product-card component.
- The background may be `{colors.canvas-warm}` to separate the shelf from adjacent white sections.

### Search results and filters

**`filter-sidebar`** — A practical filter panel for category, price range, availability, and sorting.

- Use a white background, neutral border, and compact spacing.
- Group related filters under clear headings.
- Use checkboxes for multi-select filters and select controls for single-choice options. Checked boxes, selected radio buttons, and the price slider use `{colors.blue}`.
- Make the selected state obvious: `filter-control-selected` uses a soft blue fill with blue text.
- Include a clear-all action as a blue quiet button.
- On mobile, collapse filters into a button that opens a drawer or expandable panel.
- Applying filters should preserve the current search query and other selected filters.

Search results should show the query, result count when available, sort control, and product grid. Avoid inserting a large promotional hero above search results.

### Product detail page

**`product-gallery-main`** — Large product image with a neutral background, modest rounding, and `object-fit: contain` where the full item needs to remain visible.

**`product-gallery-thumb`** — Small square thumbnails below or beside the main image. Clearly mark the selected image with a blue border. Thumbnails should remain usable on touch screens.

**`buy-box`** — A bordered white panel containing the product's purchase information:

- Product title and optional rating information.
- Current price and previous price when applicable.
- Stock status and fulfillment details when available.
- Quantity selector.
- Prominent teal Add to cart button.
- Secondary wishlist or shipping information where supported, styled as blue links or an outline button.

Keep the buy box visually distinct but not oversized. On desktop, it should sit beside the gallery; on mobile, it should appear directly after the product title and image.

### Cart and checkout patterns

Use a straightforward retail layout with clear line items, quantity controls, item subtotals, and an order summary. Make the next step obvious.

- Keep prices aligned and easy to compare.
- Make remove and quantity controls accessible; Remove and Save for later are blue text links.
- Distinguish subtotal, shipping, tax, and total.
- Do not hide important costs behind decorative interactions.
- Use the primary teal button for the main checkout action.
- Use an `info-banner` (soft blue) for shipping thresholds, delivery notes, and pickup information.

### Pagination

Use compact rectangular page controls with blue text and a clear active state (solid blue with white text). Preserve search text, category, filters, and sorting when navigating between pages. Ensure controls have accessible labels and visible focus states.

### Chat assistant invitation

**`chat-invite-tile`** — A friendly section that invites shoppers to ask for product help, project suggestions, or recommendations.

- Use the soft blue surface (`{colors.surface-blue}`).
- Use a concise heading and a short explanation of what the assistant can help with.
- Keep the tone helpful and approachable, not overly promotional.
- Make the action clear with a solid blue or blue outline button, but do not make the section compete with Add to cart or other core shopping actions.

### Footer

**`footer`** — A deep slate blue footer with white text and clearly grouped link columns.

- Organize links into useful groups such as Customer service, Shopping, About, and Account.
- Use readable column headings and compact but comfortable link spacing. Links use white or `{colors.blue-on-dark}`, with underline on hover.
- Include contact/help information and legal links where available.
- On mobile, stack columns or use accessible expandable groups.
- Avoid oversized footer typography or excessive vertical padding.

## Interaction and Accessibility

- Every interactive control must have a visible hover and keyboard-focus state.
- Use `{colors.focus}` for a clear 2px focus outline with a 2px offset so it remains distinguishable from blue selected states.
- Maintain at least 44 × 44px touch targets for primary mobile controls.
- Do not communicate status or selection by color alone; pair colors with labels, underlines, check marks, or icons. This applies especially to blue links and selected states.
- Use semantic headings in order and descriptive labels for form controls.
- Product images require meaningful alt text when they convey product information; decorative images should use empty alt text.
- Ensure text contrast meets WCAG AA where practical. `{colors.blue}` on white and white on `{colors.blue}` both meet AA for normal text; use `{colors.blue-on-dark}` for blue text on the dark surface.
- Disabled controls must look disabled and must not appear clickable.
- Provide clear empty, loading, error, and success states for search, cart, and forms.

## Responsive Behavior

### Breakpoints

| Name | Width | Key changes |
|---|---:|---|
| Small phone | ≤ 419px | Single-column content where necessary; compact header; 2-column product grid when cards remain usable |
| Phone | 420–639px | Two-column product grid; search occupies its own row; category strip scrolls horizontally |
| Tablet | 640–833px | Two- or three-column product grid; filters collapse or move above results |
| Small desktop | 834–1067px | Three-column product grid; compact sidebar |
| Desktop | 1068–1439px | Four-column product grid; full navigation |
| Wide desktop | ≥ 1440px | Five-column product grid where product card width remains readable; content max width approximately 1440px |

### Responsive rules

- Header: logo and utility actions remain visible; search moves to a full-width row on smaller screens.
- Category navigation: horizontally scrollable on mobile, never wrapped into multiple crowded rows.
- Product grids: maintain a minimum usable card width; reduce columns before shrinking text or controls.
- Filters: desktop sidebar becomes a drawer, disclosure panel, or horizontal filter row on mobile.
- Product details: gallery and buy box become a single column on mobile.
- Hero: stack image and copy vertically on narrow screens; keep the CTA visible without excessive scrolling.
- Footer: stack link groups and maintain comfortable touch spacing.

### Image behavior

- Use responsive image sizes and lazy-load below-the-fold images.
- Load the primary hero image eagerly when it is visible on initial page load.
- Preserve product aspect ratios and avoid cropping out important parts of an item.
- Use `object-fit: contain` for isolated product photography and `cover` for lifestyle/campaign imagery.
- Provide consistent placeholders while images load or when a product has no image.

## Do's and Don'ts

### Do

- Make search, categories, product listings, prices, and cart actions easy to find.
- Use deep teal for purchase actions, blue for links, selection, and secondary actions, and orange for selected promotions.
- Use blue consistently across every page: links, active navigation, filters, pagination, info messages, and the assistant tile.
- Use warm neutral backgrounds to create a friendly retail atmosphere.
- Keep product cards consistent and information-rich.
- Use promotional banners to highlight seasonal projects, sales, and featured collections.
- Show multiple products above the fold when the page's purpose is browsing.
- Use subtle borders and restrained shadows to distinguish cards.
- Keep product names, prices, and availability readable at a glance.
- Preserve existing shopping behavior and navigation patterns when changing visual styling.

### Don't

- Do not use Apple's alternating full-screen black and white product-tile presentation.
- Do not make the page feel like a luxury technology launch or minimalist portfolio.
- Do not use blue as the only accent or retain the Apple pill-button grammar.
- Do not use blue for the Add to cart button or any other purchase-completing action; that role belongs to teal.
- Do not place equal-weight solid teal and solid blue buttons next to each other.
- Do not use oversized whitespace that pushes products far below the fold.
- Do not make every control a pill or every card dramatically rounded.
- Do not add strong shadows to every component.
- Do not overuse orange, gold, pink, or lilac; teal and blue remain the primary UI colors.
- Do not use more than two shades of blue within a single component.
- Do not let promotional content obscure search, navigation, pricing, or product actions.
- Do not fabricate ratings, sale prices, availability, shipping promises, or product details.

## Content and Merchandising Direction

The visual language should support a broad range of retail products and craft supplies.

- Use category imagery that communicates the department immediately.
- Feature seasonal collections and project inspiration where relevant.
- Use concise, benefit-oriented product descriptions.
- Make sale pricing and savings clear without relying on aggressive visual clutter.
- Keep promotional labels short: Sale, New, Featured, Best seller, or similar.
- Use photography of materials, tools, finished projects, and people making things to create a welcoming craft-store atmosphere.
- Avoid generic technology imagery, abstract gradients, and sterile product renders when real product or project photography is available.

## Iteration Guide

1. Change one component or page pattern at a time.
2. Reuse the YAML tokens above rather than introducing one-off colors, radii, and spacing values.
3. Keep the header, category navigation, product cards, buttons, and form controls consistent across pages.
4. Test the design at mobile, tablet, and desktop widths after each significant change.
5. Prioritize usability and shopping clarity over decorative effects.
6. Preserve the existing routes, form behavior, query-string handling, cart handlers, and data relationships unless a separate functional change is requested.
7. When adding a new component, document its purpose, visual states, and responsive behavior.
8. When introducing a new interactive state, decide first whether it is a purchase action (teal), navigation or selection (blue), or promotion (orange).

## Known Gaps

- Exact brand assets, logo, and final campaign photography have not been specified; use existing assets where available.
- Product ratings, review counts, stock messaging, shipping estimates, and promotional pricing depend on actual application data and must not be fabricated.
- The final breakpoint behavior should be validated against the site's existing layout and implementation.
- Checkout-specific validation and payment states should follow the behavior of the existing checkout implementation.
- Seasonal campaign colors may be introduced for specific content, but should not become permanent replacements for the core palette.
- The blue values (#2A6FB0 family) and the deep slate blue surface (#1F3B4D) should be checked against final logo and photography colors and adjusted if they clash.
