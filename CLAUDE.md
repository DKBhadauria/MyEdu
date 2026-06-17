# KannadaTutor — Project Reference for Claude

## What this app does

Helps the user (speaks Hindi/English, **cannot read Kannada script**) learn spoken Kannada.
The user's name is DK ("Hello DK" appears in all page headers).

## CRITICAL output constraint

**ALL Kannada output must appear ONLY as:**
1. `KannadaRomanized` — Roman/English letters phonetically (e.g. "Namaskara")
2. `KannadaHindiScript` — Same Kannada sounds written in Devanagari (e.g. "नमस्कार")

**NEVER output actual Kannada script (ಕನ್ನಡ / ಅ ಆ ಇ etc.) anywhere in the UI.**

## Tech stack

| Layer | Technology |
|---|---|
| Backend API | ASP.NET Core 8, runs on port 8080 |
| Mobile + Desktop | .NET MAUI 9 (Android + Windows) |
| Database | EF Core 9 + SQLite (on-device only, no cloud) |
| MVVM | CommunityToolkit.Mvvm 8.3.2 |
| STT | CommunityToolkit.Maui ISpeechToText (platform native) |
| TTS | TextToSpeech.Default.SpeakAsync() (platform native, free) |
| LLM | Gemini→Groq→Cohere→HuggingFace with 3-retry + cooldown |

## Project structure

```
KannadaTutor/
├── KannadaTutor.Api/          ← ASP.NET Core 8 backend
│   ├── Controllers/TranslateController.cs
│   ├── Services/TranslationService.cs
│   ├── Services/Llm/LlmOrchestrator.cs   ← Gemini first, 3 retries
│   └── appsettings.json                   ← LLM API keys
│
├── KannadaTutor.App/          ← .NET MAUI app
│   ├── Views/                 ← TranslatorPage, HistoryPage, PhrasesPage, FavoritesPage, SettingsPage
│   ├── ViewModels/            ← ObservableObject + RelayCommand via CommunityToolkit
│   ├── Services/ApiService.cs ← calls backend REST API
│   ├── Services/LocalDbService.cs  ← SQLite CRUD
│   ├── Converters/AppConverters.cs ← registered in App.xaml
│   └── MauiProgram.cs
│
└── CLAUDE.md                  ← this file
```

## API endpoints

| Method | Route | Purpose |
|---|---|---|
| POST | /api/translate | Text→Kannada (returns romanized + Hindi script) |
| POST | /api/translate/reverse | Romanized Kannada→meaning in Hindi+English |
| POST | /api/translate/derive-hindi | Romanized Kannada→Devanagari phonetic (for edit) |
| GET | /api/phrases | Pre-built phrase library |

## LLM provider order

Always: **Gemini → Groq → Cohere → HuggingFace**
- 3 retries per provider with exponential back-off
- Rate-limit cooldown: exponential starting 30s, tracked in IMemoryCache

## Data models

**ConversationEntry** (SQLite):
- `InputText`, `KannadaRomanized`, `KannadaHindiScript`, `MeaningHindi`, `MeaningEnglish`
- `IsFavorite`, `CreatedAt`, `AudioCachePath`

**Phrase** (seeded from CommonPhrases.json):
- `EnglishText`, `HindiText`, `KannadaRomanized`, `KannadaHindiScript`, `Category`, `IsFavorite`

## Shell navigation

4 tabs (emoji only): 🔤 Translator | 🕐 History | 📚 Phrases | ⭐ Favourites
Settings is a registered Shell route (not a tab), opened via ⚙ button.

## Platform notes

- `InvariantGlobalization=true` on the API project (avoids ICU errors on Linux/Docker)
- `WindowsPackageType=None` on MAUI (unpackaged Windows build)
- **Do NOT set `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` when building the MAUI app**
- Android emulator uses `http://10.0.2.2:8080` to reach localhost API
- Android physical device: use your machine's LAN IP in Settings → API URL

## API keys (appsettings.json)

- `Gemini` — Google AI Studio key
- `Groq` — Groq console key
- `Cohere` — Cohere dashboard key
- `HuggingFace` — (optional dummy)

## UI design rules

- Warm orange gradient header (#E65C00 → #F9A825) on all pages
- Minimum 44×44px touch targets for all buttons
- Font sizes: captions 10-12sp, body 14-15sp, Kannada Romanized 20-22sp, Hindi script 17-18sp
- Orange = Kannada Romanized, Purple (#7B2FBE) = KannadaHindiScript
- All pages show "Hello DK" in top-right of header
- Touch scroll works via CollectionView (vertical) and horizontal ScrollView for category pills
