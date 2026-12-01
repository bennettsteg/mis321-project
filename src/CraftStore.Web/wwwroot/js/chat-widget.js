(function () {
  // Staff Portal pages load this same script with data-chat-context="staff" (see _AdminLayout.cshtml and
  // AdminApp/index.html) so it talks to the Staff-Portal-tier chat endpoint instead of the Storefront one -
  // without this, the widget always posted to /api/chat, which only ever resolves Guest/Customer tier, so a
  // signed-in Manager's questions were answered as if they were a customer and Manager-only tools (e.g.
  // InventoryTool) were never even offered to the model, regardless of their Staff cookie.
  const isStaffContext = document.currentScript?.dataset.chatContext === "staff";
  const CHAT_API_URL = isStaffContext ? "/api/admin/chat" : "/api/chat";
  const ANTIFORGERY_URL = "/api/admin/me";
  const ANTIFORGERY_HEADER = "X-CSRF-TOKEN";
  const STORAGE_KEY = isStaffContext ? "craftstore.chat.staff" : "craftstore.chat";
  const GREETING = isStaffContext
    ? "Hi! Ask me about product aisles, prices, exact stock levels, order lookups, or return policy."
    : "Hi! Ask me about product prices, aisle locations, stock, or our return policy.";
  const TYPE_REVEAL_MS_PER_CHAR = 12;

  let antiforgeryToken = null;

  // Per-tab state: sessionStorage survives page navigation and is cleared when the tab closes.
  const state = loadState();
  const conversation = state.messages;
  let messagesEl;
  let inputEl;
  let sendButton;
  let panelEl;
  let launcherEl;

  function loadState() {
    try {
      const saved = JSON.parse(sessionStorage.getItem(STORAGE_KEY));
      if (saved && Array.isArray(saved.messages)) {
        return { open: saved.open === true, messages: saved.messages };
      }
    } catch (err) {
      // Storage unavailable or corrupt: start a fresh conversation.
    }
    return { open: false, messages: [] };
  }

  function saveState() {
    try {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    } catch (err) {
      // Storage unavailable (e.g. private mode quota): the chat still works for this page.
    }
  }

  function buildWidget() {
    const root = document.createElement("div");
    root.className = "chat-widget";
    root.innerHTML = `
      <button class="chat-widget__launcher" id="chat-launcher" type="button" aria-label="Open chat" aria-expanded="false">
        ${chatIconSvg()}
      </button>
      <div class="chat-widget__panel" id="chat-panel" hidden>
        <header class="chat-widget__header">
          <span>Craft Store Assistant</span>
          <div class="chat-widget__header-actions">
            <button class="chat-widget__new-chat" id="chat-new-chat" type="button" aria-label="Start a new chat">${newChatIconSvg()}</button>
            <button class="chat-widget__close" id="chat-close" type="button" aria-label="Close chat">&times;</button>
          </div>
        </header>
        <div class="chat-widget__messages" id="chat-messages" aria-live="polite"></div>
        <form class="chat-widget__input-row" id="chat-form">
          <input class="chat-widget__input" id="chat-input" type="text" placeholder="Ask about products, aisles, or returns..." autocomplete="off" />
          <button class="chat-widget__send" id="chat-send" type="submit" aria-label="Send">${sendIconSvg()}</button>
        </form>
      </div>
    `;
    document.body.appendChild(root);

    launcherEl = root.querySelector("#chat-launcher");
    panelEl = root.querySelector("#chat-panel");
    messagesEl = root.querySelector("#chat-messages");
    inputEl = root.querySelector("#chat-input");
    sendButton = root.querySelector("#chat-send");

    launcherEl.addEventListener("click", togglePanel);
    root.querySelector("#chat-close").addEventListener("click", () => setOpen(false));
    root.querySelector("#chat-new-chat").addEventListener("click", startNewChat);
    root.querySelector("#chat-form").addEventListener("submit", handleSubmit);

    appendMessage("assistant", GREETING);
    for (const turn of conversation) {
      appendMessage(turn.role === "assistant" ? "assistant" : "user", turn.content);
    }

    setOpen(state.open);
  }

  function setOpen(open) {
    state.open = open;
    panelEl.hidden = !open;
    launcherEl.setAttribute("aria-expanded", String(open));
    saveState();
  }

  function togglePanel() {
    setOpen(panelEl.hidden);
    if (!panelEl.hidden) inputEl.focus();
  }

  // The launcher icon and the header's "x" both only hide/show the panel - the conversation (and its history)
  // persists across either. The header's "new chat" button is the only way to actually start over: it clears
  // the in-memory and saved conversation, leaving the panel open on a fresh greeting.
  function startNewChat() {
    conversation.length = 0;
    messagesEl.innerHTML = "";
    appendMessage("assistant", GREETING);
    saveState();
  }

  function appendMessage(role, content) {
    const el = document.createElement("div");
    el.className = `chat-widget__message chat-widget__message--${role}`;
    el.textContent = content;
    messagesEl.appendChild(el);
    messagesEl.scrollTop = messagesEl.scrollHeight;
    return el;
  }

  function showLoadingIndicator() {
    const el = document.createElement("div");
    el.className = "chat-widget__message chat-widget__message--assistant chat-widget__message--loading";
    el.innerHTML = `<span class="chat-widget__dot"></span><span class="chat-widget__dot"></span><span class="chat-widget__dot"></span>`;
    messagesEl.appendChild(el);
    messagesEl.scrollTop = messagesEl.scrollHeight;
    return el;
  }

  function typeReveal(text) {
    return new Promise((resolve) => {
      const el = appendMessage("assistant", "");
      let index = 0;
      const interval = setInterval(() => {
        el.textContent += text[index];
        index += 1;
        messagesEl.scrollTop = messagesEl.scrollHeight;
        if (index >= text.length) {
          clearInterval(interval);
          resolve();
        }
      }, TYPE_REVEAL_MS_PER_CHAR);
    });
  }

  // The Staff Portal requires every unsafe /api/admin/* request to carry an antiforgery token (see
  // AdminApiController's [AutoValidateAntiforgeryToken]), issued by GET /api/admin/me - same convention
  // AdminApp/js/api.js uses, duplicated minimally here rather than importing that module, since this script
  // loads as a plain <script>, not an ES module, and is also shared with the unauthenticated Storefront.
  async function getAntiforgeryToken() {
    if (antiforgeryToken) return antiforgeryToken;
    const response = await fetch(ANTIFORGERY_URL, { credentials: "same-origin", headers: { Accept: "application/json" } });
    if (!response.ok) return null;
    const me = await response.json();
    antiforgeryToken = me.antiforgeryToken;
    return antiforgeryToken;
  }

  async function handleSubmit(event) {
    event.preventDefault();
    const text = inputEl.value.trim();
    if (!text) return;

    inputEl.value = "";
    inputEl.disabled = true;
    sendButton.disabled = true;

    appendMessage("user", text);
    const loadingEl = showLoadingIndicator();

    try {
      const headers = { "Content-Type": "application/json" };
      if (isStaffContext) {
        const token = await getAntiforgeryToken();
        if (token) headers[ANTIFORGERY_HEADER] = token;
      }

      const response = await fetch(CHAT_API_URL, {
        method: "POST",
        credentials: "same-origin",
        headers,
        body: JSON.stringify({ message: text, history: conversation }),
      });

      loadingEl.remove();

      if (!response.ok) {
        appendMessage("assistant", "Sorry, something went wrong. Please try again.");
        return;
      }

      const data = await response.json();
      conversation.push({ role: "user", content: text });
      conversation.push({ role: "assistant", content: data.reply });
      saveState();
      await typeReveal(data.reply);
    } catch (err) {
      loadingEl.remove();
      appendMessage("assistant", "Sorry, I couldn't reach the assistant. Please try again in a moment.");
      console.error(err);
    } finally {
      inputEl.disabled = false;
      sendButton.disabled = false;
      inputEl.focus();
    }
  }

  function chatIconSvg() {
    return `<svg viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
      <path d="M4 4h16v12H7l-3 3V4z" stroke="currentColor" stroke-width="2" stroke-linejoin="round" />
    </svg>`;
  }

  function newChatIconSvg() {
    return `<svg viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
      <path d="M12 5v14M5 12h14" stroke="currentColor" stroke-width="2" stroke-linecap="round" />
    </svg>`;
  }

  function sendIconSvg() {
    return `<svg viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
      <path d="M3 11l18-7-7 18-3-8-8-3z" stroke="currentColor" stroke-width="2" stroke-linejoin="round" stroke-linecap="round" />
    </svg>`;
  }

  buildWidget();
})();
