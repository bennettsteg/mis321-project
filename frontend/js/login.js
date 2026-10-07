const API_BASE = "http://localhost:5215/api";

const form = document.getElementById("login-form");
const errorEl = document.getElementById("form-error");
const submitButton = document.getElementById("submit-button");

function showError(message) {
  errorEl.textContent = message;
  errorEl.hidden = false;
}

function clearError() {
  errorEl.hidden = true;
  errorEl.textContent = "";
}

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearError();

  const email = document.getElementById("email").value.trim();
  const password = document.getElementById("password").value;

  submitButton.disabled = true;
  try {
    const response = await fetch(`${API_BASE}/auth/login`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email, password }),
    });

    if (!response.ok) {
      const body = await response.json().catch(() => null);
      showError(body?.message || "Invalid email or password.");
      return;
    }

    const { token, email: confirmedEmail } = await response.json();
    saveAuth(token, confirmedEmail);
    window.location.href = "http://localhost:5215/";
  } catch (err) {
    showError(`Couldn't reach the server. Is the API running at ${API_BASE}?`);
    console.error(err);
  } finally {
    submitButton.disabled = false;
  }
});
