// Small DOM builders shared by the screens. Like render functions: no fetching, state or listeners.

/**
 * Banner atop every screen: eyebrow naming the area, h1, one-line lede, and optional actions on the right
 * (wrapping when narrow).
 *   pageHeader({ eyebrow: "Manager", title: "Reporting", lede: "Sales ...", actions: [node, ...] })
 */
export function pageHeader({ eyebrow, title, lede, actions = [] }) {
  const header = document.createElement("header");
  header.className = "page-header";

  const text = document.createElement("div");
  text.className = "page-header__text";
  if (eyebrow) text.append(paragraph(eyebrow, "page-header__eyebrow"));
  const h1 = document.createElement("h1");
  h1.textContent = title;
  text.append(h1);
  if (lede) {
    const p = paragraph(lede, "page-header__lede");
    p.setAttribute("aria-live", "polite");
    text.append(p);
  }
  header.append(text);

  const present = actions.filter(Boolean);
  if (present.length) {
    const group = document.createElement("div");
    group.className = "page-header__actions";
    group.append(...present);
    header.append(group);
  }
  return header;
}

function paragraph(text, className) {
  const p = document.createElement("p");
  p.className = className;
  p.textContent = text;
  return p;
}
