================================================================================
  INDIAN STOCK AI — Project Documentation
  Last Updated: June 2026
================================================================================

WHAT IS THIS?
-------------
A full-stack Indian stock market web application with:
  - Live NSE/BSE stock quotes and candlestick charts (TradingView-style)
  - Natural language stock search (type company name, not just ticker)
  - AI-powered analysis panel (ask anything about a stock)
  - Bullish / Bearish / Neutral trend detection using EMA + RSI
  - Multi-LLM fallback routing (Groq → Gemini → Mistral → Cohere → Ollama)
  - SQLite-backed caching and rate limit tracking
  - n8n webhook integration for automated market-open/close workflows

TECH STACK
----------
  Frontend   : Blazor Server (.NET 9), Bootstrap 5
  Backend    : ASP.NET Core Web API (same process as Blazor)
  Charts     : Lightweight Charts v4 by TradingView (MIT, CDN)
  JS Bridge  : chartInterop.js (Blazor JSRuntime ↔ Lightweight Charts)
  Database   : SQLite via EF Core 9
  Realtime   : SignalR (MarketHub)
  Resilience : Polly v8 (Microsoft.Extensions.Http.Resilience)
  AI/LLM     : Groq, Gemini, Mistral, Cohere, Ollama (free tier, priority chain)
  Data       : Yahoo Finance Chart API (no API key needed)
  Automation : n8n workflows (market-open, market-close, stock-alert)

HOW TO RUN
----------
  1. cd src/IndianStockAI.Web
  2. dotnet run
  3. Open http://localhost:5000 in browser
  4. SQLite database (indianstockai.db) is created automatically on first run
  5. API keys already filled in appsettings.json (Groq, Gemini, Mistral, Cohere)

================================================================================
  WHAT IS IMPLEMENTED AND WORKING
================================================================================

[1] DASHBOARD PAGE  (/)
------------------------
  - MARKET INDICES TICKER (top bar — auto-refreshes every 5 seconds):
    * Nifty 50 (^NSEI), Bank Nifty (^NSEBANK), Sensex (^BSESN), Nifty IT (^CNXIT)
    * Shows live price + % change with up/down arrows
    * Overall market trend label: "Bullish Day / Bearish Day / Flat Day" based on
      Nifty 50 direction (±0.3% threshold)
    * Last refresh time stamp shown top-right

  - TOP 10 GAINERS + TOP 10 LOSERS (auto-refreshes every 60 seconds):
    * Fetches live quotes for 100 Nifty 100 stocks in parallel (max 12 concurrent)
    * Sorts by % change → shows top 10 movers in each direction
    * Green-themed card (Gainers) | Red-themed card (Losers)
    * Click any row → navigates to that stock's detail page
    * First load: shows "Fetching quotes…" spinner (typically 2-3 seconds)

  - NATURAL LANGUAGE SEARCH: type company name (e.g. "Reliance Industries",
    "HDFC Bank", "pharma") — dropdown shows matching NSE/BSE symbols;
    clicking navigates directly to that stock's detail page
  - Symbol validation prevents bad input (spaces, invalid chars)

[2] LIVE STOCK QUOTES
---------------------
  Source: Yahoo Finance Chart API (https://query1.finance.yahoo.com/v8/finance/chart)
  No API key required. Uses Chrome User-Agent header.

  Supported symbol formats:
    RELIANCE.NS  → NSE stock
    RELIANCE.BO  → BSE stock
    ^NSEI        → Nifty 50 index
    ^BSESN       → Sensex index

  Data returned: Price, Change, Change%, Open, High, Low, Volume,
                 52-week High/Low, Exchange, Currency

  Change% fix (June 2026): GetQuoteAsync now uses range=1d (previously range=5d)
  so chartPreviousClose = actual previous session close, not 5-days-ago close.
  Open price for indices (formerly ₹0) now reads from first intraday candle as
  fallback when regularMarketOpen is 0.

  Batch fetch: GetBatchQuotesAsync() fetches up to 100 symbols in parallel with
  a semaphore cap of 12 concurrent requests (used by Gainers/Losers board).

[3] NATURAL LANGUAGE SYMBOL SEARCH
-----------------------------------
  Endpoint: GET /api/stocks/search?q=<query>
  Source  : Yahoo Finance Search API (https://query1.finance.yahoo.com/v1/finance/search)

  How it works:
    1. User types any text (company name, sector, partial name)
    2. App calls Yahoo Finance search API with that text
    3. Results filtered to EQUITY type only (no ETFs, indices noise)
    4. Returns list of {Symbol, Name, Exchange, Sector} matches
    5. Dropdown shows matches; click any → adds to watchlist

  Examples:
    "Reliance Industries"  → finds RELIANCE.NS
    "TCS"                  → finds TCS.NS
    "HDFC Bank"            → finds HDFCBANK.NS
    "IT companies"         → finds Infosys, TCS, Wipro, HCL etc.
    "pharma"               → finds Sun Pharma, Dr. Reddy's etc.

[4] STOCK DETAIL PAGE  (/stock/{symbol})
-----------------------------------------
  - Live quote header: price, change, change%, OHLV, 52W H/L
  - TradingView-style candlestick chart via Lightweight Charts v4
    * Time range buttons: 1D / 1W / 1M / 3M / 6M / 1Y / 5Y / Max
    * Volume histogram bars below price (green=up, red=down)
    * Crosshair tooltip showing OHLCV values on hover
    * Fully responsive (resizes with window)
    * Dark professional theme matching TradingView aesthetics
  - Trend badge: Bullish / Bearish / Neutral
  - AI Analysis panel (see section 6 below)

[5] TREND DETECTION  (TrendAnalysisService.cs)
-----------------------------------------------
  Uses EMA crossover + RSI confirmation:
    - Calculate EMA(9) and EMA(21) on daily closing prices
    - BULLISH : EMA(9) crosses above EMA(21) in last 3 candles
                AND last close > EMA(9)
                AND RSI(14) >= 40
    - BEARISH : EMA(9) crosses below EMA(21) in last 3 candles
                AND last close < EMA(9)
                AND RSI(14) <= 60
    - NEUTRAL : No recent crossover, or RSI contradicts signal

  Displayed as colour-coded badge on every stock card and detail page.
  Requires minimum 22 daily candles to compute.

[6] AI ANALYSIS PANEL  (AiQueryController.cs + LlmRouter.cs)
--------------------------------------------------------------
  When user types a question about a stock:

  Step 1: Fetch live quote (price, change, 52W H/L, volume)
  Step 2: Fetch 30-day daily OHLCV history
  Step 3: Calculate current trend signal (EMA/RSI)
  Step 4: Build structured prompt:
          "Stock: RELIANCE.NS | Price: ₹1262 | Change: -3.5%
           Trend: BEARISH (EMA9 < EMA21, RSI: 38)
           52W High: ₹1611 | 52W Low: ₹1259
           User question: Is this a good time to buy?"
  Step 5: Send prompt to LlmRouter → tries providers in priority order
  Step 6: Response streamed back to Blazor UI

  AI PROVIDER PRIORITY CHAIN (LlmRouter.cs):
  ┌─────────────┬─────────────────────────┬──────────────┬─────────────────────────┐
  │ Priority    │ Provider                │ Model        │ Free Limit              │
  ├─────────────┼─────────────────────────┼──────────────┼─────────────────────────┤
  │ 1 (Primary) │ Groq Cloud              │ Llama 3.3 70B│ 14,400 req/day, 6k TPM  │
  │ 2           │ Google Gemini           │ Gemini 2.0   │ 1,500 req/day, 15 RPM   │
  │ 3           │ Mistral AI              │ Mistral Small│ ~500 req/day            │
  │ 4           │ Cohere                  │ Command-R    │ 40 req/day (trial)      │
  │ 5 (Fallback)│ Ollama (local)          │ Llama 3.2    │ Unlimited, always avail │
  └─────────────┴─────────────────────────┴──────────────┴─────────────────────────┘

  On HTTP 429 (rate limit hit): automatically marks provider as limited in
  SQLite (LlmRateLimits table), resets at midnight UTC, falls through to next.
  On connection failure: also falls through.
  If ALL providers fail: returns HTTP 503.

  WHEN EACH MODEL IS USED:
  - Groq (Llama 3.3 70B): Always tried first. Fastest response (<1s).
    Used for 99% of queries during normal operation.
  - Gemini 2.0 Flash: If Groq hits 14,400 req/day limit (rare for personal use).
  - Mistral Small: If both Groq + Gemini are limited.
  - Cohere Command-R: Emergency fallback (only 40 req/day on trial).
  - Ollama (local): Final fallback, always available, no internet needed.
    Slower than cloud (~5-30s depending on hardware). Good for privacy.

  All queries are logged to SQLite (AiQueryLog table) with provider name,
  token count, and timestamp for auditing.

[7] SQLITE DATABASE  (AppDbContext.cs)
---------------------------------------
  Tables:
    Stocks           - Stock registry (symbol, name, exchange, sector)
    PriceHistory     - OHLCV candles with TTL-based caching (default 5 min)
    AiQueryLog       - Full audit log of every AI query + response
    LlmRateLimits    - Daily request counter per provider, auto-reset at midnight
    AlertSubscriptions - Price/trend alert rules (for n8n polling)
    Watchlist        - Saved watchlist symbols

  EF Core migrations manage schema. Migration applied automatically on startup.

[8] API ENDPOINTS
-----------------
  GET  /api/stocks/{symbol}           → Live quote for a symbol
  GET  /api/stocks/{symbol}/history   → OHLCV candles (?interval=1d&days=30)
  GET  /api/stocks/{symbol}/trend     → EMA/RSI trend analysis
  GET  /api/stocks/search?q={query}   → Natural language / name search
  POST /api/ai/query                  → AI analysis { symbol, question }
  POST /api/webhook/market-open       → n8n: market open trigger
  POST /api/webhook/market-close      → n8n: market close trigger
  GET  /api/webhook/check-alerts      → n8n: check active price alerts

[9] N8N INTEGRATION  (WebhookController.cs)
--------------------------------------------
  Three workflows (JSON files in n8n-workflows/):
    market-open.json   → Cron 9:15 AM IST weekdays → POST /api/webhook/market-open
    market-close.json  → Cron 3:30 PM IST weekdays → POST /api/webhook/market-close
    stock-alert.json   → Every 5 min during market hours → GET /api/webhook/check-alerts

  Webhook secret validated via X-Webhook-Secret header (set in appsettings.json).

[10] SIGNALR  (MarketHub.cs)
-----------------------------
  Hub at /markethub supports:
    SubscribeToSymbol(symbol)   → join group for live ticks
    UnsubscribeFromSymbol(symbol) → leave group
  Backend can push ticks via IHubContext<MarketHub> (wired in Phase 4).

================================================================================
  FILE STRUCTURE
================================================================================

  src/IndianStockAI.Web/
  ├── Program.cs                    ← DI, middleware, auto-migration
  ├── appsettings.json              ← All config (API keys, DB, LLM limits)
  ├── Controllers/
  │   ├── StocksController.cs       ← Quote, history, trend, search endpoints
  │   ├── AiQueryController.cs      ← AI question → LlmRouter
  │   └── WebhookController.cs      ← n8n triggers + alert checker
  ├── Hubs/
  │   └── MarketHub.cs              ← SignalR hub
  ├── Services/
  │   ├── Ai/
  │   │   ├── ILlmService.cs        ← Common interface
  │   │   ├── GroqService.cs        ← Llama 3.3 70B via Groq API
  │   │   ├── GeminiService.cs      ← Gemini 2.0 Flash
  │   │   ├── MistralService.cs     ← Mistral Small
  │   │   ├── CohereService.cs      ← Command-R
  │   │   ├── OllamaService.cs      ← Local Llama via Ollama
  │   │   └── LlmRouter.cs          ← Priority chain + 429 detection + daily reset
  │   ├── Market/
  │   │   ├── IMarketDataService.cs ← GetQuote, GetHistorical, SearchSymbols
  │   │   └── YahooFinanceService.cs← Yahoo Finance Chart + Search API
  │   ├── TrendAnalysisService.cs   ← EMA(9/21) crossover + RSI(14)
  │   └── CacheService.cs           ← SQLite OHLCV cache with TTL
  ├── Data/
  │   ├── AppDbContext.cs           ← EF Core context (6 tables)
  │   ├── Entities/                 ← Stock, PriceHistory, AiQueryLog, etc.
  │   └── Migrations/               ← EF Core InitialCreate migration
  ├── Models/                       ← DTOs: StockQuote, OhlcvData, TrendResult, etc.
  ├── Pages/
  │   ├── Dashboard.razor           ← Watchlist + natural language search
  │   ├── StockDetail.razor         ← Chart + trend + AI panel
  │   └── _Host.cshtml              ← Lightweight Charts CDN + chartInterop.js
  ├── Components/
  │   ├── StockChart.razor          ← TradingView-style chart with volume + timeframes
  │   ├── TrendBadge.razor          ← Bullish/Bearish/Neutral badge
  │   ├── StockCard.razor           ← Dashboard watchlist card
  │   └── AiResponsePanel.razor     ← AI question input + streaming answer
  └── wwwroot/
      ├── js/chartInterop.js        ← JS bridge: Blazor ↔ Lightweight Charts v4
      └── css/app.css               ← Custom styles

================================================================================
  PHASE COMPLETION STATUS
================================================================================

  Phase 1 — Scaffold, DB, Yahoo Finance quote     [COMPLETE]
  Phase 2 — TradingView-style charts, OHLCV       [COMPLETE]
  Phase 3 — LlmRouter, AI query, trend analysis   [COMPLETE]
  Phase 4 — SignalR real-time ticks, n8n webhooks [PARTIAL — hub wired, ticks pending]
  Phase 5 — Mock Trading Engine, P&L Reports      [COMPLETE]
  Phase 6 — NSE scraping, alerts UI, Zerodha full [PLANNED]

[NEW] MOCK TRADING ENGINE  (/trading)
--------------------------------------
  Portfolio tab — 5-second auto-refresh live P&L:
    * Buy/Sell positions at current market price
    * Table: Symbol | Buy Price | Current | P&L ₹ | P&L % | Qty | Value | AI Signal | Exit
    * Checkbox per row + Select All for bulk exit
    * Per-position Exit button (books P&L, returns capital to wallet)
    * Bulk Exit Selected — exits multiple at once at current prices

  Circuit Breaker — triggers automatically:
    * +10% portfolio profit → Green alert with "Book Profits" reminder
    * -5% portfolio loss   → Red alert with "Stop Loss" reminder
    * Alert shows on screen, has "Exit All" quick-action button
    * Resets when dismissed or all positions are closed

  New Order tab — Smart Position Sizing:
    * Search stocks by name/symbol (same natural language search)
    * Add multiple scripts to a basket
    * Wallet auto-divides equally: ₹1L wallet ÷ 10 scripts = ₹10K each
    * Qty auto-calculated: ₹10,000 ÷ current price = quantity
    * Toggle BUY/SELL per script or apply to all at once
    * Margin column: shows capital needed based on multiplier (Zerodha MIS style)
    * AI trend signal shown per script (BULLISH/BEARISH/NEUTRAL)
    * Single "EXECUTE ALL" button places all orders simultaneously

  Wallet Settings tab:
    * Set wallet balance (starting capital)
    * Set margin multiplier (1x / 3x / 5x / 10x / 20x)
    * Circuit breaker thresholds applied against InitialBalance

[NEW] P&L REPORTS  (/reports)
-------------------------------
  Summary cards: Today's P&L | Total All-Time | Win Rate | Trade Count
  Cumulative P&L chart — area line chart (Lightweight Charts)
  Daily Summary tab: date, trades, W/L count, day P&L, cumulative P&L
  Full Ledger tab: every closed trade with buy, exit, qty, P&L ₹/% detail
  Auto-logged when any position is exited from trading engine

[NEW] ZERODHA LIVE POSITIONS  (/zerodha)
-----------------------------------------
  Bridge module to view your real Zerodha intraday positions (read-only)
  Enter API Key + Access Token → fetches /portfolio/positions via Kite API v3
  Shows: Symbol, Exchange, Product (MIS/CNC), Qty, Avg Price, LTP, P&L, Value
  Note: Requires Zerodha Kite Connect API subscription (free for personal use)
  Access token valid for one trading session — must re-enter daily

================================================================================
  NEXT PLANNED FEATURES (Phase 4 / 5)
================================================================================

  1. Real-time price ticks pushed via SignalR to live chart (addRealtimeTick)
  2. Background price polling service (IHostedService) every 5s during market hours
  3. Watchlist persistence to SQLite (currently in-memory per session)
  4. Alert creation UI — set price-above/price-below alerts via dashboard
  5. n8n workflow JSON files — import into running n8n for automated triggers
  6. Multiple chart indicators overlay — MACD, Bollinger Bands on chart
  7. Portfolio tracker — buy price, P&L per holding
  8. NSE option chain viewer (NseService.cs — cookie session management)

================================================================================
  KNOWN LIMITATIONS
================================================================================

  - Yahoo Finance may throttle heavy usage (use Stooq as fallback for history)
  - Ollama fallback requires Ollama running locally on port 11434
  - Cohere trial tier: only 40 req/day — keep as last cloud fallback before Ollama
  - SignalR real-time ticks not yet streaming (Phase 4 in progress)
  - Watchlist resets on page refresh (Phase 5: persist to SQLite Watchlist table)

================================================================================
Current AI Flow — which model is used when:

User asks question about a stock
        │
        ▼
AiQueryController builds prompt:
  "Stock: RELIANCE.NS | Price: ₹1262 | Change: -3.5%
   Trend: BEARISH | EMA9: 1255 | EMA21: 1280 | RSI: 38
   Question: Is this a good time to buy?"
        │
        ▼
LlmRouter tries providers in order:
  1. GROQ  →  Llama 3.3 70B   (14,400 req/day free — used for 99% of queries)
  2. GEMINI →  Gemini 2.0 Flash (if Groq hits daily limit)
  3. MISTRAL → Mistral Small   (if Gemini also limited)
  4. COHERE →  Command-R       (emergency fallback, 40 req/day)
  5. OLLAMA →  Llama 3.2 local (always available, no internet)
        │
  On HTTP 429 → marks provider as limited in SQLite, tries next
  At midnight UTC → all daily limits reset automatically
  =============================================================================
  

  What was implemented
Mock Trading Engine (/trading) — 5-second auto-refresh:

Portfolio tab: live table showing Buy Price / Current / P&L ₹ / P&L % / Qty / Value / AI Signal. Individual Exit buttons + checkboxes for bulk exit.
Circuit Breaker: automatic alert when portfolio P&L hits +10% profit (green) or -5% loss (red), with a one-click "Exit All" button.
New Order tab (Smart Position Sizing):
Search any stock, add to basket
Wallet auto-divides equally across basket scripts
Qty auto-calculated: allocation ÷ current price
Per-script BUY/SELL toggle, or apply to all at once
Margin column (configurable 1x–20x, default 5x Zerodha MIS style)
AI trend signal (BULLISH/BEARISH/NEUTRAL) shown per script
Single EXECUTE ALL button places every order simultaneously
Wallet Settings tab: set balance + margin multiplier; circuit breaker uses initial balance as the base.
P&L Reports (/reports):

Summary cards: Today P&L / Total / Win Rate / Trade Count
Cumulative P&L area chart via Lightweight Charts
Daily Summary and Full Ledger tabs with every trade detail
Zerodha Live Positions (/zerodha):

Input API Key + Access Token → fetches live MIS/CNC positions via Kite Connect API v3
Shows P&L, LTP, Value per position
Instructions for how to get the access token
3 new SQLite tables: MockPortfolios, MockWallets, TradingLedger — EF migration applied automatically on startup. Nav menu updated with all 4 pages.