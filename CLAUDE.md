# IndianStockAI — Claude Code Project Memory

## What This Project Is
Indian stock market web app with AI-powered natural language querying,
TradingView-style candlestick charts (Lightweight Charts library), bullish/bearish
trend indicators, and automated data workflows via n8n.

---

## Hard Constraints (READ BEFORE ANY COMMAND)
- **Corporate laptop** — zero new software installs permitted (no admin rights)
- **Already installed**: VS Code, n8n, Ollama, SQLite
- **NuGet packages are fine** — `dotnet add package` needs no admin, installs to project
- **All AI APIs must be FREE TIER only** — no paid calls ever
- **All stock data must be FREE** — unofficial/no-key endpoints only

---

## Finalized Tech Stack

| Layer | Technology | Notes |
|---|---|---|
| Frontend | Blazor Server (.NET 8) | Server-side, real-time via SignalR built-in |
| Backend | ASP.NET Core Web API | Same project as Blazor — one `dotnet run` |
| Database | SQLite + EF Core | Via NuGet, no install needed |
| Charts | Lightweight Charts v4 (TradingView OSS) | MIT license, loaded via CDN in wwwroot |
| JS Bridge | Blazor JSRuntime interop | `chartInterop.js` in wwwroot/js |
| Automation | n8n (already running) | Calls .NET webhook endpoints |
| Retry/Fallback | Polly (NuGet) | HTTP resilience for API calls |

### AI / LLM Providers (priority order — free tier only)

| Priority | Provider | Model | Free Limit | Use Case |
|---|---|---|---|---|
| 1 (Primary) | Groq Cloud | Llama 3.3 70B, Mixtral 8x7B | 14,400 req/day, 6k TPM | Fastest, default for all queries |
| 2 | Google Gemini | Gemini 2.0 Flash | 1,500 req/day, 15 RPM | Large context, deep analysis |
| 3 | Mistral AI | Mistral 7B (La Plateforme) | Free tier, limited RPM | Code + structured reasoning |
| 4 | Cohere | Command R | 1,000 req/month (Trial) | Summarisation, RAG |
| 5 (Fallback) | Ollama (local) | Llama 3.2, Phi-3, Mistral | Unlimited — always available | Private, never rate-limited |

**Routing logic**: Try provider in order. On HTTP 429 or connection failure, mark as
rate-limited in SQLite (with daily reset timestamp) and fall through to next.

### Stock Data Sources (all free, no API key unless noted)

| Source | What it provides | Notes |
|---|---|---|
| Yahoo Finance | Real-time quotes, OHLCV, NSE/BSE symbols | No key. Use `RELIANCE.NS`, `TCS.NS` format |
| NSE India unofficial | Live NSE data, option chains | Needs session cookie management |
| Stooq | Historical OHLCV | No key, CSV download via HTTP |
| Alpha Vantage | Supplemental data | Free: 25 req/day — use as fallback only |

---

## Architecture — Single Project Layout

One `.NET 8` project hosts Blazor Server pages, API controllers, and SignalR hub.

```
IndianStockAI/
├── IndianStockAI.sln
└── src/
    └── IndianStockAI.Web/
        ├── Program.cs                     ← configures services, routes, SignalR
        ├── appsettings.json               ← all API keys go here (never hardcode)
        ├── appsettings.Development.json
        │
        ├── Controllers/
        │   ├── StocksController.cs        ← GET /api/stocks/{symbol}
        │   ├── AiQueryController.cs       ← POST /api/ai/query
        │   └── WebhookController.cs       ← POST /api/webhook/* (n8n calls these)
        │
        ├── Hubs/
        │   └── MarketHub.cs               ← SignalR: pushes live price ticks to Blazor
        │
        ├── Services/
        │   ├── Ai/
        │   │   ├── ILlmService.cs         ← interface all LLM services implement
        │   │   ├── GroqService.cs
        │   │   ├── GeminiService.cs
        │   │   ├── MistralService.cs
        │   │   ├── CohereService.cs
        │   │   ├── OllamaService.cs
        │   │   └── LlmRouter.cs           ← priority chain, 429 detection, fallback
        │   │
        │   ├── Market/
        │   │   ├── IMarketDataService.cs
        │   │   ├── YahooFinanceService.cs  ← primary real-time source
        │   │   ├── NseService.cs           ← cookie-managed NSE scraping
        │   │   └── StooqService.cs         ← historical OHLCV
        │   │
        │   ├── TrendAnalysisService.cs     ← EMA crossover → Bullish/Bearish/Neutral
        │   └── CacheService.cs             ← SQLite-backed cache with TTL
        │
        ├── Data/
        │   ├── AppDbContext.cs             ← EF Core context
        │   ├── Entities/                   ← DB model classes
        │   └── Migrations/
        │
        ├── Models/                         ← DTOs, request/response models
        │   ├── StockQuote.cs
        │   ├── OhlcvData.cs
        │   ├── TrendResult.cs
        │   └── AiQueryRequest.cs
        │
        ├── Pages/                          ← Blazor pages
        │   ├── _Host.cshtml
        │   ├── Dashboard.razor             ← watchlist, market overview
        │   ├── StockDetail.razor           ← full chart + AI query panel
        │   └── AiChat.razor                ← standalone AI query interface
        │
        ├── Components/                     ← reusable Blazor components
        │   ├── StockChart.razor            ← wraps Lightweight Charts via JS interop
        │   ├── TrendBadge.razor            ← 🟢 Bullish / 🔴 Bearish / ⚪ Neutral
        │   ├── StockCard.razor             ← summary card for watchlist
        │   └── AiResponsePanel.razor       ← renders streaming AI answer
        │
        └── wwwroot/
            ├── js/
            │   └── chartInterop.js         ← JS bridge: Blazor ↔ Lightweight Charts
            └── css/
                └── app.css

n8n-workflows/
├── market-open.json                        ← triggers at 9:15 AM IST, weekdays
├── market-close.json                       ← triggers at 3:30 PM IST, weekdays
└── stock-alert.json                        ← polls every 5 min during market hours
```

---

## SQLite Schema (target tables)

```sql
-- Core stock registry
CREATE TABLE Stocks (
    Symbol TEXT PRIMARY KEY,   -- e.g. RELIANCE.NS
    Name TEXT,
    Exchange TEXT,             -- NSE or BSE
    Sector TEXT,
    LastUpdated DATETIME
);

-- OHLCV price history
CREATE TABLE PriceHistory (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Symbol TEXT,
    Timestamp DATETIME,
    Open REAL, High REAL, Low REAL, Close REAL,
    Volume INTEGER,
    Interval TEXT,             -- 1m, 5m, 1h, 1d
    FOREIGN KEY (Symbol) REFERENCES Stocks(Symbol)
);

-- AI query audit log
CREATE TABLE AiQueryLog (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Query TEXT,
    Response TEXT,
    Provider TEXT,             -- which LLM answered
    Symbol TEXT,
    Timestamp DATETIME,
    TokensUsed INTEGER
);

-- LLM rate limit tracker (resets daily)
CREATE TABLE LlmRateLimits (
    Provider TEXT PRIMARY KEY,  -- Groq, Gemini, etc.
    RequestsToday INTEGER DEFAULT 0,
    LastReset DATETIME,
    IsLimited INTEGER DEFAULT 0  -- boolean
);

-- n8n alert subscriptions
CREATE TABLE AlertSubscriptions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Symbol TEXT,
    AlertType TEXT,            -- PRICE_ABOVE, PRICE_BELOW, TREND_CHANGE
    ThresholdValue REAL,
    IsActive INTEGER DEFAULT 1,
    CreatedAt DATETIME
);

-- User watchlist
CREATE TABLE Watchlist (
    Symbol TEXT PRIMARY KEY,
    AddedAt DATETIME,
    Notes TEXT
);
```

---

## n8n Integration Details

n8n is already installed and running locally. Three workflows:

**1. market-open** — Cron: `15 9 * * 1-5` (IST = UTC+5:30, so cron in UTC is `45 3 * * 1-5`)
→ HTTP POST to `http://localhost:5000/api/webhook/market-open`

**2. market-close** — Cron: `30 15 * * 1-5` (IST), UTC: `0 10 * * 1-5`
→ HTTP POST to `http://localhost:5000/api/webhook/market-close`

**3. stock-alert** — Cron: every 5 min during market hours
→ HTTP GET to `http://localhost:5000/api/webhook/check-alerts`
→ If response contains alerts, n8n sends desktop notification or logs

---

## Lightweight Charts Integration

The chart library is loaded via CDN in `_Host.cshtml`:
```html
<script src="https://unpkg.com/lightweight-charts/dist/lightweight-charts.standalone.production.js"></script>
```

`chartInterop.js` exposes functions Blazor calls via `JSRuntime.InvokeAsync`:
- `createChart(elementId, options)` — initialises a chart in a div
- `setCandlestickData(chartId, ohlcvArray)` — loads OHLCV data
- `addRealtimeTick(chartId, tick)` — appends a live price point
- `setTimeRange(chartId, from, to)` — zooms to time range
- `destroyChart(chartId)` — cleanup on component dispose

---

## Bullish / Bearish Trend Detection Logic

`TrendAnalysisService.cs` uses EMA crossover:
- Calculate EMA(9) and EMA(21) on closing prices
- **Bullish**: EMA(9) crosses above EMA(21) + last close > EMA(9)
- **Bearish**: EMA(9) crosses below EMA(21) + last close < EMA(9)
- **Neutral**: No recent crossover within last 3 candles

Also track RSI(14): > 60 = strengthens Bullish signal, < 40 = strengthens Bearish.

---

## AI Query Flow

When user submits a natural language query (e.g. "Is Reliance a good buy today?"):

1. `AiQueryController` receives `POST /api/ai/query { symbol, question }`
2. Fetch current quote + last 30 days OHLCV from cache/API
3. Calculate current trend signal (Bullish/Bearish/Neutral + RSI)
4. Build context prompt:
   ```
   Stock: RELIANCE.NS | Price: ₹2,847 | Change: +1.2%
   Trend: BULLISH (EMA9 > EMA21, RSI: 62)
   52W High: ₹3,024 | 52W Low: ₹2,180
   
   User question: [question here]
   
   Provide a concise analysis based on the data above.
   ```
5. Pass to `LlmRouter` → tries Groq first → fallback chain
6. Stream response back to Blazor via SignalR

---

## appsettings.json Structure

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=indianstockai.db"
  },
  "LlmProviders": {
    "Groq": {
      "ApiKey": "YOUR_GROQ_KEY",
      "BaseUrl": "https://api.groq.com/openai/v1",
      "Model": "llama-3.3-70b-versatile",
      "DailyLimit": 14400
    },
    "Gemini": {
      "ApiKey": "YOUR_GEMINI_KEY",
      "BaseUrl": "https://generativelanguage.googleapis.com/v1beta",
      "Model": "gemini-2.0-flash",
      "DailyLimit": 1500
    },
    "Mistral": {
      "ApiKey": "YOUR_MISTRAL_KEY",
      "BaseUrl": "https://api.mistral.ai/v1",
      "Model": "mistral-small-latest",
      "DailyLimit": 500
    },
    "Cohere": {
      "ApiKey": "YOUR_COHERE_KEY",
      "BaseUrl": "https://api.cohere.ai/v1",
      "Model": "command-r",
      "DailyLimit": 40
    },
    "Ollama": {
      "BaseUrl": "http://localhost:11434",
      "Model": "llama3.2",
      "DailyLimit": 999999
    }
  },
  "StockData": {
    "YahooFinanceBaseUrl": "https://query1.finance.yahoo.com",
    "NseBaseUrl": "https://www.nseindia.com/api",
    "StooqBaseUrl": "https://stooq.com/q/d/l",
    "CacheExpiryMinutes": 5,
    "HistoricalCacheDays": 30
  },
  "n8n": {
    "WebhookSecret": "YOUR_WEBHOOK_SECRET"
  }
}
```

---

## NuGet Packages to Install

Run these after `dotnet new`:
```bash
dotnet add package Microsoft.EntityFrameworkCore.Sqlite
dotnet add package Microsoft.EntityFrameworkCore.Tools
dotnet add package Microsoft.AspNetCore.SignalR
dotnet add package Polly
dotnet add package Polly.Extensions.Http
dotnet add package System.Text.Json
```

---

## Development Phases

| Phase | Goal | Status |
|---|---|---|
| 1 | Project scaffold, SQLite schema, Yahoo Finance quote fetch, basic Blazor page | **START HERE** |
| 2 | Lightweight Charts JS interop, candlestick display, OHLCV data, time range selector | Pending |
| 3 | TrendAnalysisService (EMA/RSI), LlmRouter with fallback, AI query endpoint + Blazor chat UI | Pending |
| 4 | SignalR real-time ticks, n8n webhook controller, three n8n workflows | Pending |
| 5 | NSE session management, multi-pane charts, watchlist, alert UI, polish | Pending |

---

## Coding Conventions

- Use `async/await` throughout — no `.Result` or `.Wait()`
- Inject all services via constructor DI — no `new ServiceX()` in controllers
- API keys always from `IConfiguration` — never hardcoded
- All HTTP calls wrapped in Polly retry policy (3 retries, exponential backoff)
- EF Core: use migrations, never raw SQL except for the initial schema check
- Blazor components: use `@inject` for services, `StateHasChanged()` for SignalR callbacks
- Log everything via `ILogger<T>` — use structured logging with `{Symbol}`, `{Provider}` etc.
- Target framework: `net8.0`

---

## Common Commands (run from project root)

```bash
# Start the app
dotnet run --project src/IndianStockAI.Web

# Add EF Core migration
dotnet ef migrations add MigrationName --project src/IndianStockAI.Web

# Apply migrations
dotnet ef database update --project src/IndianStockAI.Web

# Watch mode (auto-restart on file save)
dotnet watch run --project src/IndianStockAI.Web
```

---

## Context Notes

- This project was designed in a Claude.ai brainstorming session before any code was written
- All architecture decisions above are FINAL — do not suggest changing the framework, database, or LLM strategy without explicit user request
- The user is in Bengaluru, India — IST timezone applies for all scheduled jobs
- Phase 1 is the current target: scaffold + first working stock quote fetch
