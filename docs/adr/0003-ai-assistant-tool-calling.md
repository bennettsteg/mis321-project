# AI Chat Assistant uses backend-proxied tool-calling, not direct-to-Ollama or context-stuffing

The assistant must answer product-location, order-status, and return-policy questions from real app data, while initial testing runs against a local Ollama model with a planned future move to a hosted API-key model. The browser talks only to the C# backend; the backend proxies chat turns to the model and exposes tool definitions (e.g. `findProductLocation`, `getOrderStatus`) that the model invokes, which the backend executes against the database and returns to the model.

This keeps the browser from ever needing local-network access to Ollama or, later, a provider API key, and avoids CORS. Swapping model providers only touches the one proxy service, since tool-calling is the common shape across Ollama and hosted APIs. Context-stuffing (injecting all relevant data into every prompt) was rejected because it doesn't scale as the catalog or order history grows.
