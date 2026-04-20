# Product Requirements — Preply.ai (AI Interview Prep Assistant)

## Original Problem Statement
Build an AI Interview Preparation Assistant web app that takes a user's resume (PDF/DOCX/TXT) and generates personalized technical interview questions with hidden answer mode, mock-interview flow with adaptive evaluation, skills dashboard, export to PDF/Word. Re-uploading the same resume must produce different questions each time. Dark mode preferred.

## Architecture
- **Frontend**: React 19 + React Router 7 + Tailwind + Shadcn/UI + Phosphor icons + sonner toasts.
- **Backend**: FastAPI (port 8001, `/api` prefix) + Motor (MongoDB) + emergentintegrations LlmChat.
- **LLM**: Claude Sonnet 4.5 (`claude-sonnet-4-5-20250929`) via Emergent Universal LLM Key.
- **Storage**: MongoDB for profiles / question_sets / progress. Local folder (`/app/backend/uploads/`) for raw resume files. Exports in `/app/backend/exports/`.
- **Session model**: no auth. `session_id` (UUID) is returned at upload, stored in browser `localStorage`, and passed to all subsequent endpoints.

## User Personas
- Senior Software Engineers preparing for product-company loops (Google/MS/Amazon-caliber).
- Mid-level developers practicing deep technical interviews on their own stack.
- Bootcamp grads / career switchers wanting realistic interview simulation.

## Core Requirements (Static)
1. Resume upload (PDF/DOCX/TXT, ≤10MB) → AI-parsed structured profile (languages, frameworks, cloud, DBs, tools, architecture, testing, projects, seniority).
2. Personalized question generation with difficulty (Easy/Medium/Hard/Expert), category (Mixed/Architecture/Coding/Behavioral/Scenario/System Design/…) and count (5/8/12/20).
3. Each question includes: question text, answer summary, detailed hidden answer, real-world example, follow-ups, common mistakes.
4. Hidden answer mode (Show Answer toggle).
5. Mock interview mode: one question at a time, textarea, evaluate, feedback + next-difficulty adaptation, follow-up.
6. Dashboard with detected skills, experience level, strength areas, weak areas, recommended revisions, projects, progress stats.
7. Re-uploading the same resume generates a different question set (seeded diversity).
8. Export to PDF / Word (.docx).
9. Dark mode only (design spec).

## What's Been Implemented (2026-04-20)
- **Backend endpoints** (all under `/api`):
  - `POST /upload-resume` — file parse (pypdf / python-docx / txt) → Claude profile extraction → Mongo.
  - `GET /profile/{session_id}`.
  - `POST /generate-questions` — Claude generates diverse question set with seeded randomness.
  - `POST /evaluate-answer` — Claude rating/score/feedback/follow-up/next-difficulty.
  - `GET /progress/{session_id}` — accuracy, avg score, by-category, by-difficulty, weak/strong topics, history.
  - `POST /export` — PDF (reportlab) or DOCX (python-docx).
- **Frontend routes**:
  - `/` Landing (hero + drag-drop upload + feature grid + stack showcase).
  - `/dashboard` Candidate profile (bento grid of skills, strength/weak/recommended cards, projects, stats).
  - `/practice` Question deck with difficulty/category/count selectors, regenerate, per-card Show Answer accordion, PDF/DOCX export.
  - `/interview` Mock interview flow (start screen → one-question cards → evaluation panel → next).
- **Design**: Dark (zinc-950 base) + electric-blue primary, Outfit/IBM Plex Sans/JetBrains Mono fonts, Phosphor duotone icons, glow borders on active cards, staggered reveal animations.
- **Testing**: 14/14 backend tests passed (pytest, including diversity check, export magic-byte verification, error cases).

## Prioritized Backlog
### P0
- None outstanding.

### P1
- Add `session_id` index on `progress` and `question_sets` collections.
- Add `asyncio.wait_for` bounds around Claude calls to prevent worker starvation.
- Pydantic max-length on `user_answer` / `questions[]` in export.

### P2
- Pre-built coding challenges (code editor) based on resume stack.
- Text-based system-design diagram generation.
- Weak-topic revision roadmap page (auto generated).
- Multi-session history (if user wants persistence across browsers — needs optional auth).
- Voice mock interview (speech in, TTS interviewer).
- Team/enterprise mode with shareable interview packs.

## Next Tasks
1. Wire up the P1 performance/safety polish items.
2. Add a "Smart Daily Practice" surface (P2) that picks N weak-area questions each day.
3. Optional: add Emergent Google Login behind a toggle so power users can carry history across devices.
