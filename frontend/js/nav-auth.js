function renderNavAuth() {
  const container = document.getElementById("nav-auth");
  if (!container) return;

  const auth = getAuth();
  container.innerHTML = "";

  if (auth?.token) {
    const emailEl = document.createElement("span");
    emailEl.className = "global-nav__auth-email";
    emailEl.textContent = auth.email;

    const logoutButton = document.createElement("button");
    logoutButton.type = "button";
    logoutButton.className = "global-nav__auth-button";
    logoutButton.textContent = "Log out";
    logoutButton.addEventListener("click", () => {
      clearAuth();
      renderNavAuth();
    });

    container.append(emailEl, logoutButton);
  } else {
    const loginLink = document.createElement("a");
    loginLink.href = "login.html";
    loginLink.className = "global-nav__auth-button";
    loginLink.textContent = "Sign in";

    const registerLink = document.createElement("a");
    registerLink.href = "register.html";
    registerLink.className = "global-nav__auth-button";
    registerLink.textContent = "Register";

    container.append(loginLink, registerLink);
  }
}

renderNavAuth();
