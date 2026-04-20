import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { ArrowClockwise, DownloadSimple, FilePdf, FileDoc, SlidersHorizontal, Sparkle } from "@phosphor-icons/react";
import { toast } from "sonner";
import { generateQuestions, exportPack } from "../lib/api";
import { getSession, getStoredProfile, getStoredQuestions, setStoredQuestions } from "../lib/session";
import QuestionCard from "../components/QuestionCard";

const DIFFICULTIES = ["Easy", "Medium", "Hard", "Expert"];
const CATEGORIES = ["Mixed", "Beginner", "Intermediate", "Advanced", "Scenario", "Architecture", "Coding", "Behavioral", "System Design"];
const COUNTS = [5, 8, 12, 20];

export default function Practice() {
  const nav = useNavigate();
  const [sid, setSid] = useState(null);
  const [profile, setProfile] = useState(null);
  const [difficulty, setDifficulty] = useState("Medium");
  const [category, setCategory] = useState("Mixed");
  const [count, setCount] = useState(8);
  const [questions, setQuestions] = useState([]);
  const [loading, setLoading] = useState(false);
  const [exporting, setExporting] = useState(null);

  useEffect(() => {
    const s = getSession();
    if (!s) { nav("/"); return; }
    setSid(s);
    setProfile(getStoredProfile());
    setQuestions(getStoredQuestions());
  }, [nav]);

  const onGenerate = async () => {
    if (!sid) return;
    setLoading(true);
    try {
      const { questions: qs } = await generateQuestions({ session_id: sid, difficulty, category, count });
      if (!qs?.length) throw new Error("No questions generated");
      setQuestions(qs);
      setStoredQuestions(qs);
      toast.success(`Generated ${qs.length} fresh questions.`);
    } catch (e) {
      console.error(e);
      const status = e?.response?.status;
      const detail = e?.response?.data?.detail;
      if (status === 402) {
        toast.error(detail || "Universal LLM Key balance exhausted", {
          duration: 10000,
          description: "Go to Profile → Universal Key → Add Balance to top up.",
        });
      } else if (status === 503) {
        toast.error("AI provider temporarily unavailable. Please try again.");
      } else if (e?.code === "ECONNABORTED") {
        toast.error("Generation timed out. The AI is slow right now — please retry.");
      } else {
        toast.error(detail || "Generation failed. Try again.");
      }
    } finally {
      setLoading(false);
    }
  };

  const onExport = async (format) => {
    if (!questions.length) { toast.error("Generate questions first."); return; }
    setExporting(format);
    try {
      await exportPack({
        session_id: sid,
        format,
        questions,
        title: `${profile?.target_role || "Interview"} Prep Pack — ${difficulty}`,
      });
      toast.success(`Exported ${format.toUpperCase()}.`);
    } catch (e) {
      toast.error("Export failed.");
    } finally {
      setExporting(null);
    }
  };

  return (
    <div className="px-6 md:px-12 lg:px-20 py-10 max-w-7xl mx-auto">
      <div className="flex flex-col md:flex-row md:items-end md:justify-between gap-5 mb-8">
        <div>
          <span className="text-[11px] font-mono uppercase tracking-[0.25em] text-zinc-500">Practice mode</span>
          <h1 className="font-heading text-4xl md:text-5xl font-black tracking-tighter text-zinc-50 mt-1">
            Question <span className="text-blue-500">deck</span>.
          </h1>
          <p className="text-zinc-400 mt-2 max-w-xl">
            Generate a fresh set of personalized questions. Hit regenerate for a completely new set every time.
          </p>
        </div>
      </div>

      {/* Controls */}
      <div className="bg-zinc-900 border border-zinc-800 rounded-2xl p-5 md:p-6 mb-8">
        <div className="flex items-center gap-2 mb-4">
          <SlidersHorizontal size={16} weight="duotone" className="text-blue-400" />
          <span className="text-[10px] font-mono uppercase tracking-[0.25em] text-zinc-500">Configure</span>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-4 gap-4">
          <SelectField label="Difficulty" value={difficulty} options={DIFFICULTIES} onChange={setDifficulty} testid="difficulty-select" />
          <SelectField label="Category"   value={category}   options={CATEGORIES}   onChange={setCategory}   testid="category-select" />
          <SelectField label="Count"      value={String(count)} options={COUNTS.map(String)} onChange={(v) => setCount(Number(v))} testid="count-select" />

          <button
            onClick={onGenerate}
            disabled={loading}
            data-testid="generate-questions-btn"
            className="self-end flex items-center justify-center gap-2 bg-blue-600 hover:bg-blue-700 text-white rounded-md px-5 py-2.5 text-sm font-medium transition-colors disabled:opacity-60 disabled:cursor-not-allowed h-[42px]"
          >
            {loading ? (
              <><span className="w-4 h-4 rounded-full border-2 border-white/40 border-t-white animate-spin" /> Generating…</>
            ) : (
              <><Sparkle size={16} weight="duotone" /> {questions.length ? "Regenerate" : "Generate Questions"}</>
            )}
          </button>
        </div>

        {questions.length > 0 && (
          <div className="flex flex-wrap gap-2 mt-5 pt-5 border-t border-zinc-800">
            <button
              onClick={onGenerate}
              disabled={loading}
              data-testid="regen-btn"
              className="flex items-center gap-2 text-xs text-zinc-300 hover:text-zinc-50 bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 rounded-md px-3 py-2 transition-colors disabled:opacity-60"
            >
              <ArrowClockwise size={14} weight="duotone" /> Fresh set
            </button>
            <button
              onClick={() => onExport("pdf")}
              disabled={exporting}
              data-testid="export-pdf-btn"
              className="flex items-center gap-2 text-xs text-zinc-300 hover:text-zinc-50 bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 rounded-md px-3 py-2 transition-colors disabled:opacity-60"
            >
              <FilePdf size={14} weight="duotone" /> {exporting === "pdf" ? "Exporting…" : "Export PDF"}
            </button>
            <button
              onClick={() => onExport("docx")}
              disabled={exporting}
              data-testid="export-docx-btn"
              className="flex items-center gap-2 text-xs text-zinc-300 hover:text-zinc-50 bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 rounded-md px-3 py-2 transition-colors disabled:opacity-60"
            >
              <FileDoc size={14} weight="duotone" /> {exporting === "docx" ? "Exporting…" : "Export Word"}
            </button>
          </div>
        )}
      </div>

      {/* Questions */}
      {loading ? (
        <div className="grid place-items-center py-20 text-zinc-500">
          <div className="w-12 h-12 rounded-full border-2 border-zinc-800 border-t-blue-500 animate-spin mb-4" />
          <p className="text-sm font-mono">Claude is crafting your questions…</p>
        </div>
      ) : questions.length === 0 ? (
        <div className="border-2 border-dashed border-zinc-800 rounded-2xl p-16 text-center">
          <Sparkle size={32} weight="duotone" className="text-blue-400 mx-auto mb-4" />
          <h3 className="font-heading text-xl font-semibold text-zinc-50 mb-2">No questions yet</h3>
          <p className="text-sm text-zinc-500 max-w-md mx-auto">
            Pick your difficulty and category, then hit Generate. Every generation produces a fresh, unique set.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
          {questions.map((q, i) => (
            <QuestionCard key={q.id || i} q={q} index={i} />
          ))}
        </div>
      )}
    </div>
  );
}

function SelectField({ label, value, options, onChange, testid }) {
  return (
    <div>
      <label className="text-[10px] font-mono uppercase tracking-[0.2em] text-zinc-500 block mb-1.5">{label}</label>
      <select
        data-testid={testid}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        className="w-full bg-zinc-950 border border-zinc-800 focus:border-blue-500 focus:ring-1 focus:ring-blue-500 rounded-md text-zinc-50 px-3 py-2.5 text-sm outline-none transition-colors"
      >
        {options.map((o) => (
          <option key={o} value={o} className="bg-zinc-900">{o}</option>
        ))}
      </select>
    </div>
  );
}
