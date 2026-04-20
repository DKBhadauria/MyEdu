import { useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import { ArrowRight, PaperPlaneTilt, Eye, EyeSlash, CheckCircle, XCircle, Warning, SpinnerGap, Stop, Lightning } from "@phosphor-icons/react";
import { toast } from "sonner";
import { DifficultyBadge, CategoryBadge } from "../components/DifficultyBadge";
import { generateQuestions, evaluateAnswer } from "../lib/api";
import { getSession, getStoredProfile } from "../lib/session";

const DIFFICULTIES = ["Easy", "Medium", "Hard", "Expert"];

export default function Interview() {
  const nav = useNavigate();
  const [sid, setSid] = useState(null);
  const [profile, setProfile] = useState(null);

  const [started, setStarted] = useState(false);
  const [difficulty, setDifficulty] = useState("Medium");
  const [queue, setQueue] = useState([]);
  const [index, setIndex] = useState(0);
  const [answer, setAnswer] = useState("");
  const [evalResult, setEvalResult] = useState(null);
  const [showHint, setShowHint] = useState(false);
  const [loading, setLoading] = useState(false);
  const [evaluating, setEvaluating] = useState(false);

  useEffect(() => {
    const s = getSession();
    if (!s) { nav("/"); return; }
    setSid(s);
    setProfile(getStoredProfile());
  }, [nav]);

  const current = queue[index];
  const score = useMemo(() => queue.filter((_, i) => i < index).length, [queue, index]);

  const loadInitial = async (d = difficulty) => {
    setLoading(true);
    try {
      const { questions } = await generateQuestions({ session_id: sid, difficulty: d, category: "Mixed", count: 5 });
      if (!questions?.length) throw new Error("No questions");
      setQueue(questions);
      setIndex(0);
      setAnswer("");
      setEvalResult(null);
      setShowHint(false);
      setStarted(true);
    } catch (e) {
      const status = e?.response?.status;
      const detail = e?.response?.data?.detail;
      if (status === 402) {
        toast.error(detail || "Universal LLM Key balance exhausted", {
          duration: 10000,
          description: "Top up in Profile → Universal Key → Add Balance.",
        });
      } else if (status === 503) {
        toast.error("AI provider temporarily unavailable. Retry shortly.");
      } else {
        toast.error(detail || "Failed to start session.");
      }
    } finally {
      setLoading(false);
    }
  };

  const refillIfNeeded = async (nextDifficulty) => {
    if (index + 1 >= queue.length - 1) {
      try {
        const { questions } = await generateQuestions({ session_id: sid, difficulty: nextDifficulty, category: "Mixed", count: 3 });
        setQueue((q) => [...q, ...questions]);
      } catch {}
    }
  };

  const onSubmit = async () => {
    if (!answer.trim() || !current) { toast.error("Type your answer first."); return; }
    setEvaluating(true);
    try {
      const res = await evaluateAnswer({
        session_id: sid,
        question_id: current.id,
        question: current.question,
        expected: current.answer_summary,
        user_answer: answer,
        difficulty: current.difficulty,
        category: current.category,
      });
      setEvalResult(res);
      await refillIfNeeded(res.next_difficulty || current.difficulty);
    } catch (e) {
      const status = e?.response?.status;
      const detail = e?.response?.data?.detail;
      if (status === 402) {
        toast.error(detail || "Universal LLM Key balance exhausted", { duration: 10000 });
      } else if (status === 503) {
        toast.error("AI temporarily unavailable. Retry shortly.");
      } else {
        toast.error(detail || "Evaluation failed.");
      }
    } finally {
      setEvaluating(false);
    }
  };

  const onNext = () => {
    setIndex((i) => i + 1);
    setAnswer("");
    setEvalResult(null);
    setShowHint(false);
  };

  const onEnd = () => {
    setStarted(false);
    setQueue([]);
    setIndex(0);
    setAnswer("");
    setEvalResult(null);
    toast.success("Session ended. Check your dashboard for stats.");
    nav("/dashboard");
  };

  if (!started) {
    return (
      <div className="px-6 md:px-12 lg:px-20 py-16 max-w-3xl mx-auto">
        <div className="text-center mb-10">
          <span className="text-[11px] font-mono uppercase tracking-[0.25em] text-zinc-500">Mock interview</span>
          <h1 className="font-heading text-4xl md:text-6xl font-black tracking-tighter text-zinc-50 mt-2">
            One question.<br/><span className="text-blue-500">Real feedback.</span>
          </h1>
          <p className="text-zinc-400 mt-4 max-w-xl mx-auto">
            You'll be asked questions one at a time, tailored to {profile?.target_role || "your stack"}. Claude evaluates each answer and adapts difficulty.
          </p>
        </div>

        <div className="bg-zinc-900 border border-zinc-800 rounded-2xl p-7">
          <label className="text-[10px] font-mono uppercase tracking-[0.25em] text-zinc-500 block mb-3">Starting difficulty</label>
          <div className="grid grid-cols-4 gap-2 mb-6">
            {DIFFICULTIES.map((d) => (
              <button
                key={d}
                onClick={() => setDifficulty(d)}
                data-testid={`start-diff-${d.toLowerCase()}`}
                className={`px-3 py-2.5 rounded-md text-sm font-medium transition-all border ${
                  difficulty === d
                    ? "bg-blue-600 border-blue-500 text-white"
                    : "bg-zinc-950 border-zinc-800 text-zinc-400 hover:border-zinc-700 hover:text-zinc-200"
                }`}
              >
                {d}
              </button>
            ))}
          </div>

          <button
            onClick={() => loadInitial()}
            disabled={loading}
            data-testid="start-mock-interview-button"
            className="w-full flex items-center justify-center gap-2 bg-blue-600 hover:bg-blue-700 text-white font-medium rounded-md px-5 py-3 transition-colors disabled:opacity-60"
          >
            {loading ? <><SpinnerGap size={18} className="animate-spin" /> Preparing your interviewer…</> : <>Begin Interview <ArrowRight size={16} weight="bold" /></>}
          </button>
        </div>
      </div>
    );
  }

  if (!current) {
    return (
      <div className="p-20 text-center">
        <CheckCircle size={48} weight="duotone" className="text-emerald-400 mx-auto mb-4" />
        <h2 className="font-heading text-2xl font-bold text-zinc-50">Session complete</h2>
        <button onClick={onEnd} className="mt-6 bg-blue-600 hover:bg-blue-700 text-white rounded-md px-5 py-2.5 text-sm font-medium" data-testid="session-end-btn">
          Back to Dashboard
        </button>
      </div>
    );
  }

  return (
    <div className="px-6 md:px-12 lg:px-20 py-10 max-w-4xl mx-auto">
      {/* Progress bar */}
      <div className="flex items-center justify-between mb-8">
        <div className="flex items-center gap-3">
          <span className="font-mono text-[10px] uppercase tracking-[0.25em] text-zinc-500">Question</span>
          <span className="font-heading font-bold text-zinc-50 text-lg" data-testid="question-counter">{index + 1}</span>
          <span className="text-zinc-600">/</span>
          <span className="text-zinc-500">{queue.length}</span>
        </div>
        <button
          onClick={onEnd}
          data-testid="end-interview-btn"
          className="flex items-center gap-1.5 text-xs text-zinc-400 hover:text-rose-400 bg-zinc-900 hover:bg-rose-500/5 border border-zinc-800 hover:border-rose-500/30 rounded-md px-3 py-2 transition-colors"
        >
          <Stop size={12} weight="duotone" /> End session
        </button>
      </div>

      {/* Question card */}
      <div className="relative bg-zinc-900 border border-blue-500/30 rounded-2xl p-7 md:p-9 glow-border overflow-hidden">
        <div className="absolute top-0 left-0 right-0 h-px bg-gradient-to-r from-transparent via-blue-500/50 to-transparent" />

        <div className="flex items-center gap-2 flex-wrap mb-5">
          <DifficultyBadge value={current.difficulty} />
          <CategoryBadge value={current.category} />
          {current.technology && (
            <span className="text-[10px] font-mono text-blue-400 bg-blue-500/10 border border-blue-500/20 px-2 py-0.5 rounded">
              {current.technology}
            </span>
          )}
        </div>

        <h2 className="font-heading text-2xl md:text-3xl font-semibold text-zinc-50 leading-tight tracking-tight">
          {current.question}
        </h2>

        {!evalResult && (
          <div className="mt-6 space-y-3">
            <textarea
              value={answer}
              onChange={(e) => setAnswer(e.target.value)}
              placeholder="Type your answer like you're speaking in a real interview…"
              rows={7}
              data-testid="answer-textarea"
              className="w-full bg-zinc-950 border border-zinc-800 focus:border-blue-500 focus:ring-1 focus:ring-blue-500 rounded-md text-zinc-100 placeholder:text-zinc-600 p-4 outline-none font-body text-[15px] leading-relaxed resize-y"
            />
            <div className="flex flex-wrap items-center justify-between gap-2">
              <button
                onClick={() => setShowHint(!showHint)}
                data-testid="toggle-hint-btn"
                className="flex items-center gap-1.5 text-xs text-zinc-400 hover:text-zinc-200 bg-zinc-950 hover:bg-zinc-900 border border-zinc-800 rounded-md px-3 py-2 transition-colors"
              >
                {showHint ? <EyeSlash size={14} weight="duotone" /> : <Eye size={14} weight="duotone" />}
                {showHint ? "Hide" : "Show"} hint
              </button>
              <button
                onClick={onSubmit}
                disabled={evaluating || !answer.trim()}
                data-testid="submit-answer-btn"
                className="flex items-center gap-2 bg-blue-600 hover:bg-blue-700 text-white rounded-md px-5 py-2.5 text-sm font-medium transition-colors disabled:opacity-50 disabled:cursor-not-allowed"
              >
                {evaluating ? <><SpinnerGap size={16} className="animate-spin" /> Evaluating…</> : <>Submit Answer <PaperPlaneTilt size={14} weight="duotone" /></>}
              </button>
            </div>

            {showHint && (
              <div className="reveal-enter p-4 bg-amber-500/5 border border-amber-500/20 rounded-lg">
                <div className="text-[10px] font-mono uppercase tracking-[0.25em] text-amber-400 mb-1.5">Hint (expected direction)</div>
                <p className="text-sm text-zinc-300 leading-relaxed">{current.answer_summary}</p>
              </div>
            )}
          </div>
        )}

        {evalResult && <EvalPanel evalResult={evalResult} current={current} onNext={onNext} />}
      </div>
    </div>
  );
}

function EvalPanel({ evalResult, current, onNext }) {
  const rating = evalResult.rating;
  const toneMap = {
    "Excellent":        { ring: "border-emerald-500/30 bg-emerald-500/5", text: "text-emerald-400", Icon: CheckCircle },
    "Good":             { ring: "border-blue-500/30 bg-blue-500/5",       text: "text-blue-400",    Icon: Lightning },
    "Needs Improvement":{ ring: "border-rose-500/30 bg-rose-500/5",       text: "text-rose-400",    Icon: Warning },
  };
  const tone = toneMap[rating] || toneMap["Good"];
  const Icon = tone.Icon;

  return (
    <div className="reveal-enter mt-6 space-y-5">
      <div className={`flex items-center gap-3 p-4 rounded-lg border ${tone.ring}`}>
        <Icon size={22} weight="duotone" className={tone.text} />
        <div className="flex-1">
          <div className="flex items-center gap-3">
            <span className={`font-heading font-bold ${tone.text}`} data-testid="eval-rating">{rating}</span>
            <span className="font-mono text-xs text-zinc-500">Score: <span className="text-zinc-200">{evalResult.score}/100</span></span>
          </div>
          <p className="text-sm text-zinc-300 mt-1 leading-relaxed" data-testid="eval-feedback">{evalResult.feedback}</p>
        </div>
      </div>

      {evalResult.improvement_suggestions?.length > 0 && (
        <div className="bg-zinc-950 border border-zinc-800 rounded-lg p-4">
          <div className="text-[10px] font-mono uppercase tracking-[0.25em] text-zinc-500 mb-2">Improvement suggestions</div>
          <ul className="space-y-1.5">
            {evalResult.improvement_suggestions.map((s, i) => (
              <li key={i} className="text-sm text-zinc-300 flex gap-2"><span className="text-blue-500">›</span>{s}</li>
            ))}
          </ul>
        </div>
      )}

      <div className="bg-zinc-950 border border-zinc-800 rounded-lg p-4">
        <div className="text-[10px] font-mono uppercase tracking-[0.25em] text-zinc-500 mb-2">Model answer</div>
        <p className="text-sm text-zinc-300 leading-relaxed whitespace-pre-line">{current.detailed_answer}</p>
      </div>

      {evalResult.follow_up_question && (
        <div className="bg-blue-500/5 border border-blue-500/20 rounded-lg p-4">
          <div className="text-[10px] font-mono uppercase tracking-[0.25em] text-blue-400 mb-2">Follow-up the interviewer would ask</div>
          <p className="text-sm text-zinc-200 leading-relaxed">{evalResult.follow_up_question}</p>
        </div>
      )}

      <button
        onClick={onNext}
        data-testid="next-question-btn"
        className="w-full flex items-center justify-center gap-2 bg-blue-600 hover:bg-blue-700 text-white rounded-md px-5 py-3 font-medium transition-colors"
      >
        Next Question <ArrowRight size={16} weight="bold" />
      </button>
    </div>
  );
}
