# Decoupled ASP.NET Core Web API with a static JS/HTML/CSS frontend

The stack requires a C# backend and a JS/HTML/CSS frontend. We could have used server-rendered Razor Pages/MVC with JS layered on top, or a fully decoupled JSON API consumed by plain JS. We chose the decoupled Web API: the storefront (filters, cart) and the AI chat assistant (streaming responses) both need fetch-based interactivity that server-rendered pages fight against, and a decoupled API lets frontend and backend be built and tested independently.
