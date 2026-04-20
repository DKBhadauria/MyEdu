from fastapi import FastAPI, APIRouter, UploadFile, File, HTTPException, Form
from fastapi.responses import FileResponse, JSONResponse
from dotenv import load_dotenv
from starlette.middleware.cors import CORSMiddleware
from motor.motor_asyncio import AsyncIOMotorClient
import os
import io
import json
import uuid
import random
import logging
from pathlib import Path
from datetime import datetime, timezone
from typing import List, Optional, Dict, Any

from pydantic import BaseModel, Field

from pypdf import PdfReader
import docx as docx_lib

from reportlab.lib.pagesizes import letter
from reportlab.lib.styles import getSampleStyleSheet, ParagraphStyle
from reportlab.lib.units import inch
from reportlab.lib import colors
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, PageBreak, Table, TableStyle
from reportlab.lib.enums import TA_LEFT

from docx import Document as DocxDocument
from docx.shared import Pt, RGBColor, Inches

from emergentintegrations.llm.chat import LlmChat, UserMessage

ROOT_DIR = Path(__file__).parent
load_dotenv(ROOT_DIR / ".env")

UPLOADS_DIR = ROOT_DIR / "uploads"
EXPORTS_DIR = ROOT_DIR / "exports"
UPLOADS_DIR.mkdir(exist_ok=True)
EXPORTS_DIR.mkdir(exist_ok=True)

mongo_url = os.environ["MONGO_URL"]
client = AsyncIOMotorClient(mongo_url)
db = client[os.environ["DB_NAME"]]

EMERGENT_LLM_KEY = os.environ["EMERGENT_LLM_KEY"]
PRIMARY_MODEL = ("gemini", "gemini-2.5-flash")
FALLBACK_MODEL = ("anthropic", "claude-haiku-4-5-20251001")

app = FastAPI(title="AI Interview Prep")
api_router = APIRouter(prefix="/api")

logging.basicConfig(level=logging.INFO, format="%(asctime)s - %(name)s - %(levelname)s - %(message)s")
logger = logging.getLogger(__name__)


# -----------------------------
# Models
# -----------------------------
class CandidateProfile(BaseModel):
    session_id: str
    filename: str
    years_of_experience: Optional[float] = 0
    experience_level: str = "Entry"  # Entry / Mid / Senior / Staff+
    target_role: Optional[str] = None
    programming_languages: List[str] = []
    frameworks: List[str] = []
    cloud_technologies: List[str] = []
    databases: List[str] = []
    tools: List[str] = []
    architecture_patterns: List[str] = []
    testing_frameworks: List[str] = []
    projects: List[Dict[str, Any]] = []
    roles_responsibilities: List[str] = []
    strength_areas: List[str] = []
    weak_areas: List[str] = []
    recommended_topics: List[str] = []
    summary: Optional[str] = None
    created_at: str = Field(default_factory=lambda: datetime.now(timezone.utc).isoformat())


class GenerateQuestionsRequest(BaseModel):
    session_id: str
    difficulty: Optional[str] = "Medium"  # Easy / Medium / Hard / Expert
    category: Optional[str] = "Mixed"     # Beginner / Intermediate / Advanced / Scenario / Architecture / Coding / Behavioral / Mixed
    count: int = 8
    focus_tech: Optional[List[str]] = None


class QuestionItem(BaseModel):
    id: str
    question: str
    difficulty: str
    category: str
    technology: Optional[str] = None
    answer_summary: str
    detailed_answer: str
    example: str
    follow_ups: List[str] = []
    common_mistakes: List[str] = []


class EvaluateAnswerRequest(BaseModel):
    session_id: str
    question_id: str
    question: str
    expected: str
    user_answer: str
    difficulty: str = "Medium"
    category: str = "Mixed"


class EvaluationResult(BaseModel):
    rating: str            # Excellent / Good / Needs Improvement
    score: int             # 0-100
    feedback: str
    improvement_suggestions: List[str]
    follow_up_question: Optional[str] = None
    next_difficulty: Optional[str] = None


class ProgressRecord(BaseModel):
    session_id: str
    question_id: str
    question: str
    category: str
    difficulty: str
    rating: str
    score: int
    created_at: str = Field(default_factory=lambda: datetime.now(timezone.utc).isoformat())


class ExportRequest(BaseModel):
    session_id: str
    format: str  # "pdf" or "docx"
    questions: List[QuestionItem]
    title: Optional[str] = "Interview Prep Question Pack"


# -----------------------------
# Helpers
# -----------------------------
def extract_text_from_file(path: Path, content_type: str) -> str:
    suffix = path.suffix.lower()
    try:
        if suffix == ".pdf" or "pdf" in content_type:
            reader = PdfReader(str(path))
            return "\n".join((p.extract_text() or "") for p in reader.pages)
        if suffix in (".docx",) or "officedocument.wordprocessingml" in content_type:
            doc = docx_lib.Document(str(path))
            return "\n".join(p.text for p in doc.paragraphs)
        if suffix in (".txt", ".md") or content_type.startswith("text/"):
            return path.read_text(encoding="utf-8", errors="ignore")
    except Exception as e:
        logger.exception(f"extraction failed: {e}")
    # Fallback: try read bytes
    try:
        return path.read_text(encoding="utf-8", errors="ignore")
    except Exception:
        return ""


def new_llm(session_id: str, system_message: str, provider_model=None) -> LlmChat:
    p, m = provider_model or PRIMARY_MODEL
    return LlmChat(
        api_key=EMERGENT_LLM_KEY,
        session_id=session_id,
        system_message=system_message,
    ).with_model(p, m)


async def llm_call_with_fallback(session_id: str, system_message: str, prompt: str) -> str:
    """Call primary model, fall back to secondary on gateway errors."""
    import asyncio as _asyncio
    try:
        chat = new_llm(session_id, system_message, PRIMARY_MODEL)
        return await _asyncio.wait_for(chat.send_message(UserMessage(text=prompt)), timeout=40)
    except Exception as e:
        msg = str(e)
        logger.warning(f"Primary LLM failed ({PRIMARY_MODEL}): {msg[:160]}. Falling back.")
        if "Budget has been exceeded" in msg:
            raise
        chat = new_llm(session_id + "-fb", system_message, FALLBACK_MODEL)
        return await _asyncio.wait_for(chat.send_message(UserMessage(text=prompt)), timeout=40)


def parse_json_loose(raw: str) -> Any:
    """Parse JSON that may be wrapped in markdown code fences."""
    s = raw.strip()
    if s.startswith("```"):
        # remove starting ```json or ```
        s = s.split("\n", 1)[1] if "\n" in s else s
        if s.endswith("```"):
            s = s[: -3]
        if s.startswith("json"):
            s = s[4:]
    # attempt to locate first { or [
    for start_char, end_char in (("{", "}"), ("[", "]")):
        i = s.find(start_char)
        if i != -1:
            j = s.rfind(end_char)
            if j != -1 and j > i:
                try:
                    return json.loads(s[i : j + 1])
                except Exception:
                    continue
    return json.loads(s)


async def ai_extract_profile(resume_text: str, session_id: str) -> Dict[str, Any]:
    system_msg = (
        "You are a senior technical recruiter and resume parser. "
        "Extract structured information from resumes into clean JSON. "
        "Return ONLY valid JSON, no prose, no code fences."
    )
    prompt = f"""Analyze this resume text and output a JSON object with this exact shape:

{{
  "years_of_experience": number,
  "experience_level": "Entry" | "Mid" | "Senior" | "Staff+",
  "target_role": string or null,
  "programming_languages": [strings],
  "frameworks": [strings],
  "cloud_technologies": [strings],
  "databases": [strings],
  "tools": [strings],
  "architecture_patterns": [strings],
  "testing_frameworks": [strings],
  "projects": [{{"name": string, "description": string, "tech": [strings]}}],
  "roles_responsibilities": [strings],
  "strength_areas": [strings - top 3 technical strengths],
  "weak_areas": [strings - topics the candidate likely needs to revise given role/seniority],
  "recommended_topics": [strings - 5 topics to revise before interviews],
  "summary": string - 2-3 sentence candidate summary
}}

Map seniority as: <2yrs=Entry, 2-5=Mid, 5-9=Senior, 10+=Staff+.
Infer missing fields reasonably. If resume is empty/unreadable, return minimal defaults.

RESUME:
\"\"\"{resume_text[:15000]}\"\"\"
"""
    response = await llm_call_with_fallback(f"{session_id}-parse", system_msg, prompt)
    try:
        data = parse_json_loose(response)
    except Exception as e:
        logger.error(f"Profile parse failed: {e}\nRaw: {response[:400]}")
        data = {}
    return data


async def ai_generate_questions(profile: Dict[str, Any], req: GenerateQuestionsRequest) -> List[QuestionItem]:
    system_msg = (
        "You are a senior interviewer from a top product-based tech company (Google, Microsoft, Amazon-caliber). "
        "You craft realistic, deep interview questions tailored to the candidate's resume. "
        "Tone: professional, supportive, interview-realistic. Return ONLY valid JSON, no prose."
    )

    # Seed for diversity so every call produces different questions
    seed = random.randint(10000, 999999)
    focus = req.focus_tech or (
        profile.get("frameworks", [])[:2]
        + profile.get("programming_languages", [])[:2]
        + profile.get("cloud_technologies", [])[:1]
    )

    prompt = f"""Generate {req.count} UNIQUE interview questions for this candidate.

CANDIDATE PROFILE:
{json.dumps(profile, indent=2)[:4000]}

CONSTRAINTS:
- Difficulty: {req.difficulty}  (Easy / Medium / Hard / Expert)
- Category focus: {req.category}  (use one of: Beginner, Intermediate, Advanced, Scenario, Architecture, Coding, Behavioral, System Design, or Mixed)
- Focus technologies: {focus}
- Diversity seed (use this to vary questions so repeated runs give different questions): {seed}

OUTPUT FORMAT (JSON array, exactly {req.count} items):
[
  {{
    "question": "The interviewer question text (realistic, specific to their stack/projects)",
    "difficulty": "Easy|Medium|Hard|Expert",
    "category": "one of the categories listed above",
    "technology": "primary tech this question targets",
    "answer_summary": "2-3 line crisp expected answer",
    "detailed_answer": "6-10 sentence deep explanation an ideal candidate would give. Include trade-offs, patterns, gotchas.",
    "example": "Concrete real-world example or scenario illustrating the concept",
    "follow_ups": ["3 deeper follow-up questions an interviewer would ask"],
    "common_mistakes": ["3 common mistakes candidates make on this question"]
  }}
]

Rules:
- Personalize heavily to the candidate's stack, projects, and seniority.
- Each question must feel distinct. No near-duplicates.
- Avoid generic "what is X" questions for Hard/Expert — prefer scenario/design/trade-off questions.
- Keep tone professional and interview-realistic.

Return ONLY the JSON array.
"""
    response = await llm_call_with_fallback(f"{req.session_id}-gen-{uuid.uuid4().hex[:8]}", system_msg, prompt)
    try:
        raw_items = parse_json_loose(response)
    except Exception as e:
        logger.error(f"Question parse failed: {e}\nRaw: {response[:400]}")
        raw_items = []

    items: List[QuestionItem] = []
    for it in raw_items:
        try:
            items.append(
                QuestionItem(
                    id=str(uuid.uuid4()),
                    question=it.get("question", ""),
                    difficulty=it.get("difficulty", req.difficulty or "Medium"),
                    category=it.get("category", req.category or "Mixed"),
                    technology=it.get("technology"),
                    answer_summary=it.get("answer_summary", ""),
                    detailed_answer=it.get("detailed_answer", ""),
                    example=it.get("example", ""),
                    follow_ups=it.get("follow_ups", []) or [],
                    common_mistakes=it.get("common_mistakes", []) or [],
                )
            )
        except Exception as e:
            logger.warning(f"Skip malformed question: {e}")
    return items


async def ai_evaluate(req: EvaluateAnswerRequest) -> EvaluationResult:
    system_msg = (
        "You are a senior interviewer evaluating candidate answers. "
        "Be fair, specific, and encouraging. Return ONLY valid JSON."
    )
    prompt = f"""Evaluate this candidate's answer.

QUESTION ({req.difficulty} / {req.category}):
{req.question}

EXPECTED ANSWER SUMMARY:
{req.expected}

CANDIDATE ANSWER:
{req.user_answer}

Return JSON:
{{
  "rating": "Excellent" | "Good" | "Needs Improvement",
  "score": 0-100 integer,
  "feedback": "2-4 sentence specific feedback, reference what they got right/wrong",
  "improvement_suggestions": [3 concrete, actionable suggestions],
  "follow_up_question": "a deeper follow-up question tailored to their answer",
  "next_difficulty": "Easy|Medium|Hard|Expert — the recommended next question difficulty based on performance"
}}
Only the JSON.
"""
    response = await llm_call_with_fallback(f"{req.session_id}-eval-{uuid.uuid4().hex[:6]}", system_msg, prompt)
    try:
        data = parse_json_loose(response)
    except Exception as e:
        logger.error(f"Eval parse failed: {e}\nRaw: {response[:400]}")
        data = {
            "rating": "Needs Improvement",
            "score": 0,
            "feedback": "Could not evaluate the answer. Please try again.",
            "improvement_suggestions": [],
            "follow_up_question": None,
            "next_difficulty": req.difficulty,
        }
    return EvaluationResult(**data)


# -----------------------------
# Routes
# -----------------------------
@api_router.get("/")
async def root():
    return {"message": "AI Interview Prep API", "status": "ok"}


@api_router.post("/upload-resume")
async def upload_resume(file: UploadFile = File(...)):
    allowed = {".pdf", ".docx", ".txt", ".md"}
    ext = Path(file.filename or "").suffix.lower()
    if ext not in allowed:
        raise HTTPException(status_code=400, detail=f"Unsupported file type {ext}. Use PDF, DOCX, or TXT.")

    session_id = str(uuid.uuid4())
    saved_name = f"{session_id}{ext}"
    saved_path = UPLOADS_DIR / saved_name

    contents = await file.read()
    if len(contents) == 0:
        raise HTTPException(status_code=400, detail="Empty file")
    if len(contents) > 10 * 1024 * 1024:
        raise HTTPException(status_code=400, detail="File too large (max 10MB)")
    saved_path.write_bytes(contents)

    resume_text = extract_text_from_file(saved_path, file.content_type or "")
    if not resume_text.strip():
        raise HTTPException(status_code=400, detail="Could not extract any text from the resume.")

    parsed = await ai_extract_profile(resume_text, session_id)

    profile = CandidateProfile(
        session_id=session_id,
        filename=file.filename or saved_name,
        years_of_experience=float(parsed.get("years_of_experience") or 0),
        experience_level=parsed.get("experience_level") or "Entry",
        target_role=parsed.get("target_role"),
        programming_languages=parsed.get("programming_languages") or [],
        frameworks=parsed.get("frameworks") or [],
        cloud_technologies=parsed.get("cloud_technologies") or [],
        databases=parsed.get("databases") or [],
        tools=parsed.get("tools") or [],
        architecture_patterns=parsed.get("architecture_patterns") or [],
        testing_frameworks=parsed.get("testing_frameworks") or [],
        projects=parsed.get("projects") or [],
        roles_responsibilities=parsed.get("roles_responsibilities") or [],
        strength_areas=parsed.get("strength_areas") or [],
        weak_areas=parsed.get("weak_areas") or [],
        recommended_topics=parsed.get("recommended_topics") or [],
        summary=parsed.get("summary"),
    )

    await db.profiles.insert_one({**profile.model_dump(), "resume_text_excerpt": resume_text[:6000]})
    return profile.model_dump()


@api_router.get("/profile/{session_id}")
async def get_profile(session_id: str):
    prof = await db.profiles.find_one({"session_id": session_id}, {"_id": 0, "resume_text_excerpt": 0})
    if not prof:
        raise HTTPException(status_code=404, detail="Profile not found")
    return prof


@api_router.post("/generate-questions")
async def generate_questions(req: GenerateQuestionsRequest):
    prof = await db.profiles.find_one({"session_id": req.session_id}, {"_id": 0})
    if not prof:
        raise HTTPException(status_code=404, detail="Profile not found")
    try:
        questions = await ai_generate_questions(prof, req)
    except Exception as e:
        msg = str(e)
        logger.error(f"generate-questions failed: {msg}")
        if "Budget has been exceeded" in msg or "budget" in msg.lower():
            raise HTTPException(status_code=402, detail="Your Universal LLM Key balance is exhausted. Please top up in Profile → Universal Key → Add Balance.")
        if "502" in msg or "BadGateway" in msg:
            raise HTTPException(status_code=503, detail="The AI provider is temporarily unavailable. Please try again in a moment.")
        raise HTTPException(status_code=500, detail=f"Question generation failed: {msg[:200]}")
    if not questions:
        raise HTTPException(status_code=502, detail="The AI returned an empty set. Please try again.")
    # store latest set for export convenience
    await db.question_sets.insert_one({
        "session_id": req.session_id,
        "created_at": datetime.now(timezone.utc).isoformat(),
        "difficulty": req.difficulty,
        "category": req.category,
        "count": req.count,
        "questions": [q.model_dump() for q in questions],
    })
    return {"questions": [q.model_dump() for q in questions]}


@api_router.post("/evaluate-answer")
async def evaluate_answer(req: EvaluateAnswerRequest):
    try:
        result = await ai_evaluate(req)
    except Exception as e:
        msg = str(e)
        logger.error(f"evaluate-answer failed: {msg}")
        if "Budget has been exceeded" in msg or "budget" in msg.lower():
            raise HTTPException(status_code=402, detail="Your Universal LLM Key balance is exhausted. Please top up in Profile → Universal Key → Add Balance.")
        if "502" in msg or "BadGateway" in msg:
            raise HTTPException(status_code=503, detail="The AI provider is temporarily unavailable. Please try again.")
        raise HTTPException(status_code=500, detail=f"Evaluation failed: {msg[:200]}")
    record = ProgressRecord(
        session_id=req.session_id,
        question_id=req.question_id,
        question=req.question,
        category=req.category,
        difficulty=req.difficulty,
        rating=result.rating,
        score=result.score,
    )
    await db.progress.insert_one(record.model_dump())
    return result.model_dump()


@api_router.get("/progress/{session_id}")
async def get_progress(session_id: str):
    records = await db.progress.find({"session_id": session_id}, {"_id": 0}).to_list(1000)
    total = len(records)
    if total == 0:
        return {
            "total_attempts": 0,
            "average_score": 0,
            "accuracy": 0,
            "by_category": {},
            "by_difficulty": {},
            "weak_topics": [],
            "strong_topics": [],
            "history": [],
        }
    avg = sum(r["score"] for r in records) / total
    excellent = sum(1 for r in records if r["rating"] == "Excellent")
    good = sum(1 for r in records if r["rating"] == "Good")
    accuracy = round(((excellent + good) / total) * 100, 1)

    by_cat: Dict[str, Dict[str, Any]] = {}
    by_diff: Dict[str, Dict[str, Any]] = {}
    for r in records:
        c = r["category"]
        by_cat.setdefault(c, {"count": 0, "score_sum": 0})
        by_cat[c]["count"] += 1
        by_cat[c]["score_sum"] += r["score"]

        d = r["difficulty"]
        by_diff.setdefault(d, {"count": 0, "score_sum": 0})
        by_diff[d]["count"] += 1
        by_diff[d]["score_sum"] += r["score"]

    for v in by_cat.values():
        v["avg"] = round(v["score_sum"] / v["count"], 1)
    for v in by_diff.values():
        v["avg"] = round(v["score_sum"] / v["count"], 1)

    sorted_cats = sorted(by_cat.items(), key=lambda x: x[1]["avg"])
    weak = [c for c, v in sorted_cats[:3] if v["avg"] < 70]
    strong = [c for c, v in sorted_cats[::-1][:3] if v["avg"] >= 75]

    return {
        "total_attempts": total,
        "average_score": round(avg, 1),
        "accuracy": accuracy,
        "by_category": by_cat,
        "by_difficulty": by_diff,
        "weak_topics": weak,
        "strong_topics": strong,
        "history": records[-20:],
    }


@api_router.post("/export")
async def export_questions(req: ExportRequest):
    fmt = req.format.lower()
    if fmt not in ("pdf", "docx"):
        raise HTTPException(status_code=400, detail="format must be 'pdf' or 'docx'")

    filename = f"interview-pack-{req.session_id[:8]}-{uuid.uuid4().hex[:6]}.{fmt}"
    out_path = EXPORTS_DIR / filename

    if fmt == "pdf":
        _build_pdf(out_path, req.title or "Interview Prep", req.questions)
    else:
        _build_docx(out_path, req.title or "Interview Prep", req.questions)

    return FileResponse(
        path=str(out_path),
        filename=filename,
        media_type="application/pdf" if fmt == "pdf" else "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    )


def _build_pdf(path: Path, title: str, questions: List[QuestionItem]):
    doc = SimpleDocTemplate(str(path), pagesize=letter, topMargin=0.6 * inch, bottomMargin=0.6 * inch)
    styles = getSampleStyleSheet()
    title_style = ParagraphStyle("t", parent=styles["Title"], textColor=colors.HexColor("#2563eb"))
    h_style = ParagraphStyle("h", parent=styles["Heading2"], textColor=colors.HexColor("#111827"))
    sub_style = ParagraphStyle("s", parent=styles["Heading4"], textColor=colors.HexColor("#374151"))
    body_style = ParagraphStyle("b", parent=styles["BodyText"], textColor=colors.HexColor("#1f2937"), leading=14)
    mono_style = ParagraphStyle("m", parent=styles["BodyText"], fontName="Helvetica", textColor=colors.HexColor("#4b5563"))

    story = [Paragraph(title, title_style), Spacer(1, 0.15 * inch),
             Paragraph(f"Generated: {datetime.now().strftime('%Y-%m-%d %H:%M')} • Questions: {len(questions)}", mono_style),
             Spacer(1, 0.25 * inch)]
    for idx, q in enumerate(questions, 1):
        story.append(Paragraph(f"Q{idx}. {q.question}", h_style))
        story.append(Paragraph(f"<b>Difficulty:</b> {q.difficulty} &nbsp;&nbsp; <b>Category:</b> {q.category} &nbsp;&nbsp; <b>Tech:</b> {q.technology or '-'}", mono_style))
        story.append(Spacer(1, 0.1 * inch))
        story.append(Paragraph("<b>Answer Summary</b>", sub_style))
        story.append(Paragraph(q.answer_summary, body_style))
        story.append(Spacer(1, 0.08 * inch))
        story.append(Paragraph("<b>Detailed Answer</b>", sub_style))
        story.append(Paragraph(q.detailed_answer, body_style))
        story.append(Spacer(1, 0.08 * inch))
        story.append(Paragraph("<b>Example</b>", sub_style))
        story.append(Paragraph(q.example, body_style))
        story.append(Spacer(1, 0.08 * inch))
        if q.follow_ups:
            story.append(Paragraph("<b>Follow-up Questions</b>", sub_style))
            for f in q.follow_ups:
                story.append(Paragraph(f"• {f}", body_style))
            story.append(Spacer(1, 0.08 * inch))
        if q.common_mistakes:
            story.append(Paragraph("<b>Common Mistakes</b>", sub_style))
            for m in q.common_mistakes:
                story.append(Paragraph(f"• {m}", body_style))
        story.append(Spacer(1, 0.2 * inch))
        if idx < len(questions):
            story.append(PageBreak())
    doc.build(story)


def _build_docx(path: Path, title: str, questions: List[QuestionItem]):
    doc = DocxDocument()
    doc.add_heading(title, level=0)
    p = doc.add_paragraph()
    p.add_run(f"Generated: {datetime.now().strftime('%Y-%m-%d %H:%M')} • Questions: {len(questions)}").italic = True

    for idx, q in enumerate(questions, 1):
        doc.add_heading(f"Q{idx}. {q.question}", level=2)
        meta = doc.add_paragraph()
        meta.add_run(f"Difficulty: {q.difficulty}   •   Category: {q.category}   •   Tech: {q.technology or '-'}").italic = True

        doc.add_heading("Answer Summary", level=3)
        doc.add_paragraph(q.answer_summary)

        doc.add_heading("Detailed Answer", level=3)
        doc.add_paragraph(q.detailed_answer)

        doc.add_heading("Example", level=3)
        doc.add_paragraph(q.example)

        if q.follow_ups:
            doc.add_heading("Follow-up Questions", level=3)
            for f in q.follow_ups:
                doc.add_paragraph(f, style="List Bullet")
        if q.common_mistakes:
            doc.add_heading("Common Mistakes", level=3)
            for m in q.common_mistakes:
                doc.add_paragraph(m, style="List Bullet")

        if idx < len(questions):
            doc.add_page_break()
    doc.save(str(path))


# -----------------------------
# Mount
# -----------------------------
app.include_router(api_router)

app.add_middleware(
    CORSMiddleware,
    allow_credentials=True,
    allow_origins=os.environ.get("CORS_ORIGINS", "*").split(","),
    allow_methods=["*"],
    allow_headers=["*"],
)


@app.on_event("shutdown")
async def shutdown_db_client():
    client.close()
