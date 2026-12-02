// Small DOM builders shared by the Staff Portal screens. Like render functions, they only build nodes: no fetching,
// no state, no listeners.

/**
 * The banner at the top of every screen: a small eyebrow naming the area, the screen's h1, a one-line lede saying what
 * is on screen, and optional actions on the right (wrapping below on narrow screens).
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
