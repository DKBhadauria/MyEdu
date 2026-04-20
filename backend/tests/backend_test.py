"""
Backend API tests for AI Interview Prep app.
Covers: upload-resume, profile fetch, question generation (+ diversity),
evaluate-answer, progress, export (pdf/docx), and input validation.
"""
import os
import io
import pytest
import requests

BASE_URL = os.environ.get("REACT_APP_BACKEND_URL", "https://resume-to-questions.preview.emergentagent.com").rstrip("/")
API = f"{BASE_URL}/api"

# Claude Sonnet 4.5 via litellm can be slow
LLM_TIMEOUT = 300
SAMPLE_RESUME_PATH = "/tmp/sample_resume.txt"


@pytest.fixture(scope="session")
def session_profile():
    """Upload the sample resume once and share the session_id."""
    assert os.path.exists(SAMPLE_RESUME_PATH), "sample resume missing"
    with open(SAMPLE_RESUME_PATH, "rb") as f:
        files = {"file": ("sample_resume.txt", f, "text/plain")}
        r = requests.post(f"{API}/upload-resume", files=files, timeout=LLM_TIMEOUT)
    assert r.status_code == 200, f"upload failed: {r.status_code} {r.text[:300]}"
    data = r.json()
    assert "session_id" in data and data["session_id"]
    return data


# ---------- Health ----------
def test_root_healthy():
    r = requests.get(f"{API}/", timeout=30)
    assert r.status_code == 200
    j = r.json()
    assert j.get("status") == "ok"


# ---------- Upload & profile ----------
def test_upload_resume_returns_profile(session_profile):
    d = session_profile
    # sanity on parsed fields (Claude may sometimes miss; but resume is rich)
    assert isinstance(d.get("programming_languages"), list)
    assert isinstance(d.get("frameworks"), list)
    assert isinstance(d.get("cloud_technologies"), list)
    assert d.get("experience_level") in ("Entry", "Mid", "Senior", "Staff+")
    assert "years_of_experience" in d
    assert isinstance(d.get("projects"), list)
    assert isinstance(d.get("strength_areas"), list)
    assert isinstance(d.get("weak_areas"), list)
    assert isinstance(d.get("recommended_topics"), list)
    # sample resume mentions C# / .NET; allow any tech but ensure non-empty
    assert len(d["programming_languages"]) + len(d["frameworks"]) > 0


def test_upload_resume_rejects_unsupported_ext():
    payload = io.BytesIO(b"\x89PNG not-a-real-jpg")
    files = {"file": ("photo.jpg", payload, "image/jpeg")}
    r = requests.post(f"{API}/upload-resume", files=files, timeout=60)
    assert r.status_code == 400
    assert "unsupported" in r.text.lower() or "use pdf" in r.text.lower()


def test_get_profile(session_profile):
    sid = session_profile["session_id"]
    r = requests.get(f"{API}/profile/{sid}", timeout=30)
    assert r.status_code == 200
    prof = r.json()
    assert prof["session_id"] == sid
    # _id must be excluded
    assert "_id" not in prof
    assert "resume_text_excerpt" not in prof


def test_get_profile_not_found():
    r = requests.get(f"{API}/profile/non-existent-session-xyz", timeout=30)
    assert r.status_code == 404


# ---------- Question generation ----------
def _post_with_retry(url, json_body, retries=3):
    import time
    last = None
    for attempt in range(retries):
        try:
            r = requests.post(url, json=json_body, timeout=LLM_TIMEOUT)
            if r.status_code == 200:
                return r
            last = r
            # retry on upstream gateway errors
            if r.status_code in (502, 503, 504):
                time.sleep(5)
                continue
            return r
        except requests.exceptions.RequestException as e:
            last = e
            time.sleep(5)
    if isinstance(last, requests.Response):
        return last
    raise last


@pytest.fixture(scope="session")
def first_question_set(session_profile):
    sid = session_profile["session_id"]
    payload = {"session_id": sid, "difficulty": "Easy", "category": "Mixed", "count": 3}
    r = _post_with_retry(f"{API}/generate-questions", payload, retries=3)
    assert r.status_code == 200, f"gen failed: {r.status_code} {r.text[:300]}"
    data = r.json()
    assert "questions" in data
    assert isinstance(data["questions"], list)
    assert len(data["questions"]) >= 2  # allow some slack
    return data["questions"]


def test_generate_questions_shape(first_question_set):
    q = first_question_set[0]
    for k in ("id", "question", "difficulty", "category",
              "answer_summary", "detailed_answer", "example",
              "follow_ups", "common_mistakes"):
        assert k in q, f"missing {k}"
    assert isinstance(q["follow_ups"], list)
    assert isinstance(q["common_mistakes"], list)
    assert q["question"].strip() != ""


def test_generate_questions_diversity(session_profile, first_question_set):
    """Second call should produce mostly different question texts."""
    sid = session_profile["session_id"]
    payload = {"session_id": sid, "difficulty": "Easy", "category": "Mixed", "count": 3}
    r = _post_with_retry(f"{API}/generate-questions", payload, retries=3)
    assert r.status_code == 200
    second = r.json()["questions"]
    first_texts = {q["question"].strip() for q in first_question_set}
    second_texts = {q["question"].strip() for q in second}
    # Two lists should not be identical
    assert first_texts != second_texts, "questions identical across runs"
    # Overlap should be minimal
    overlap = first_texts & second_texts
    assert len(overlap) <= 1, f"too much overlap: {overlap}"


def test_generate_questions_unknown_session():
    r = requests.post(f"{API}/generate-questions",
                      json={"session_id": "bogus", "difficulty": "Easy", "category": "Mixed", "count": 3},
                      timeout=60)
    assert r.status_code == 404


# ---------- Evaluate ----------
def test_evaluate_answer(session_profile, first_question_set):
    sid = session_profile["session_id"]
    q = first_question_set[0]
    body = {
        "session_id": sid,
        "question_id": q["id"],
        "question": q["question"],
        "expected": q["answer_summary"],
        "user_answer": "I would use dependency injection and follow SOLID principles. "
                       "For scaling, use caching, async processing and horizontal scale.",
        "difficulty": q["difficulty"],
        "category": q["category"],
    }
    r = _post_with_retry(f"{API}/evaluate-answer", body, retries=3)
    assert r.status_code == 200, r.text[:300]
    res = r.json()
    assert res["rating"] in ("Excellent", "Good", "Needs Improvement")
    assert isinstance(res["score"], int)
    assert 0 <= res["score"] <= 100
    assert isinstance(res["improvement_suggestions"], list)


# ---------- Progress ----------
def test_progress(session_profile):
    sid = session_profile["session_id"]
    r = requests.get(f"{API}/progress/{sid}", timeout=30)
    assert r.status_code == 200
    p = r.json()
    for k in ("total_attempts", "average_score", "accuracy",
              "by_category", "by_difficulty", "weak_topics",
              "strong_topics", "history"):
        assert k in p
    assert p["total_attempts"] >= 1  # at least one eval from previous test
    assert isinstance(p["history"], list)


def test_progress_empty_session():
    r = requests.get(f"{API}/progress/empty-session-xyz", timeout=30)
    assert r.status_code == 200
    p = r.json()
    assert p["total_attempts"] == 0
    assert p["history"] == []


# ---------- Export ----------
def _min_question_payload():
    return {
        "id": "q1",
        "question": "Explain CQRS trade-offs",
        "difficulty": "Medium",
        "category": "Architecture",
        "technology": ".NET",
        "answer_summary": "Separates read/write models",
        "detailed_answer": "CQRS splits reads from writes, improving scalability but adds complexity.",
        "example": "Order system with separate read db.",
        "follow_ups": ["When not to use CQRS?"],
        "common_mistakes": ["Applying it everywhere"],
    }


def test_export_pdf(session_profile):
    sid = session_profile["session_id"]
    payload = {"session_id": sid, "format": "pdf",
               "questions": [_min_question_payload()], "title": "Pack"}
    r = requests.post(f"{API}/export", json=payload, timeout=60)
    assert r.status_code == 200
    assert "application/pdf" in r.headers.get("content-type", "").lower()
    assert r.content[:4] == b"%PDF"


def test_export_docx(session_profile):
    sid = session_profile["session_id"]
    payload = {"session_id": sid, "format": "docx",
               "questions": [_min_question_payload()], "title": "Pack"}
    r = requests.post(f"{API}/export", json=payload, timeout=60)
    assert r.status_code == 200
    assert "wordprocessingml" in r.headers.get("content-type", "").lower() or \
           "officedocument" in r.headers.get("content-type", "").lower()
    # docx is a zip; signature is PK
    assert r.content[:2] == b"PK"


def test_export_bad_format(session_profile):
    sid = session_profile["session_id"]
    payload = {"session_id": sid, "format": "rtf",
               "questions": [_min_question_payload()]}
    r = requests.post(f"{API}/export", json=payload, timeout=30)
    assert r.status_code == 400
