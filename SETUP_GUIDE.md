# Kannada Tutor — Setup Guide

## Step 1: Get Free API Keys

### 1. Google Gemini (Primary LLM — 15 RPM free)
1. Go to https://aistudio.google.com
2. Sign in with Google account
3. Click "Get API Key" → Create API key
4. Copy the key

### 2. Groq (Fallback LLM — 30 RPM free, fastest)
1. Go to https://console.groq.com
2. Sign up / Sign in
3. API Keys → Create API Key
4. Copy the key

### 3. Cohere (Fallback LLM — 20 RPM free)
1. Go to https://dashboard.cohere.com
2. Sign up → API Keys
3. Copy the trial key

### 4. HuggingFace (Fallback LLM — free)
1. Go to https://huggingface.co/settings/tokens
2. New Token → Read access → Generate
3. Copy the token

### 5. Google Cloud TTS (4 million characters/month free)
1. Go to https://console.cloud.google.com
2. Create project → Enable "Cloud Text-to-Speech API"
3. APIs & Services → Credentials → Create API Key
4. Copy the key

---

## Step 2: Configure the Backend

Edit `KannadaTutor.Api/appsettings.json`:
```json
{
  "LlmProviders": {
    "Gemini": { "ApiKey": "YOUR_GEMINI_KEY" },
    "Groq": { "ApiKey": "YOUR_GROQ_KEY" },
    "Cohere": { "ApiKey": "YOUR_COHERE_KEY" },
    "HuggingFace": { "ApiKey": "YOUR_HF_TOKEN" }
  },
  "GoogleCloud": {
    "TtsApiKey": "YOUR_GOOGLE_CLOUD_KEY"
  }
}
```

---

## Step 3: Run the Backend

### Option A — Run Locally (for development)
```powershell
cd KannadaTutor.Api
$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = "1"
dotnet run
# API will be available at http://localhost:8080
```

### Option B — Run with Docker
```bash
# Copy .env.example to .env and fill in your keys
cp .env.example .env
# Edit .env with your API keys
docker-compose up -d
# API will be available at http://localhost:8080
```

### Option C — Deploy to Render.com (free cloud, for mobile access)
1. Push code to GitHub
2. Go to https://render.com → New Web Service
3. Connect your GitHub repo
4. Root directory: `KannadaTutor.Api`
5. Build command: `dotnet publish -c Release`
6. Start command: `dotnet KannadaTutor.Api.dll`
7. Add environment variables (your API keys)
8. Deploy → Copy the URL (e.g., `https://kannada-tutor.onrender.com`)

---

## Step 4: Build the Mobile App

### For Android (install on your phone)
```powershell
cd KannadaTutor.App
$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = "1"
dotnet publish -f net8.0-android -c Release
# APK will be in: bin/Release/net8.0-android/publish/
```

Transfer the `.apk` file to your Android phone and install it.
(Enable "Install from unknown sources" in phone settings first)

### For Windows (run as desktop app)
```powershell
cd KannadaTutor.App
$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = "1"
dotnet run -f net8.0-windows10.0.19041.0
```

---

## Step 5: Configure the App

1. Open the app → go to **Settings** tab
2. Set the **API Server URL**:
   - Android Emulator: `http://10.0.2.2:8080`
   - Physical phone on same WiFi: `http://<your-PC-local-IP>:8080`
   - Cloud deployment: `https://your-app.onrender.com`
3. Tap **Test Connection** to verify
4. Tap **Save**

---

## How to Use

### Translate Hindi/English → Kannada
1. Open **Translate** tab
2. Select language: English or Hindi
3. Type or speak a word/sentence
4. Tap **Translate**
5. See output in:
   - **Roman/English letters** (e.g., "Namaskara")
   - **Hindi/Devanagari letters** (e.g., "नमस्कार")
6. Tap **🔊 Listen** to hear the correct Kannada pronunciation
7. Tap **☆ Favorite** to save it

### Understand Kannada → Hindi/English
1. Select language: **Kannada**
2. Type what you heard in Roman (English) letters
3. Tap Translate → see meaning in Hindi and English

### Common Phrases
- Go to **Phrases** tab
- Browse by category (Greetings, Food, Directions, etc.)
- Tap **🔊** to hear pronunciation
- Search any phrase in English or Hindi

### History
- All translations saved automatically
- View in **History** tab
- Swipe or tap trash icon to delete individual entries
- "Clear All" to remove everything

---

## Project Structure
```
KannadaTutor/
├── KannadaTutor.Api/     ← Backend (ASP.NET Core 8)
├── KannadaTutor.App/     ← Mobile app (.NET MAUI)
├── docker-compose.yml    ← Docker deployment
└── .env.example          ← API key template
```

## Free Tier Limits Summary
| Service | Free Limit | Used For |
|---|---|---|
| Google Gemini | 15 req/min, 1M tokens/day | Primary translation |
| Groq | 30 req/min | Fallback translation |
| Cohere | 20 req/min | 2nd fallback |
| HuggingFace | ~10 req/min | 3rd fallback |
| Google Cloud TTS | 4M chars/month | Kannada audio |

The app auto-switches between providers when one hits its limit, so translations will always work.
