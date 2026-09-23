const AUTH_STORAGE_KEY = "craftstore.auth";

function saveAuth(token, email) {
  sessionStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify({ token, email }));
}

function getAuth() {
  try {
    return JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY));
  } catch {
    return null;
  }
}

function clearAuth() {
  sessionStorage.removeItem(AUTH_STORAGE_KEY);
}

function authHeaders() {
  const auth = getAuth();
  return auth?.token ? { Authorization: `Bearer ${auth.token}` } : {};
}
