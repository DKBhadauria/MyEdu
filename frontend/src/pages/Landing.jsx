import { useCallback, useState } from "react";
import { useNavigate } from "react-router-dom";
import { UploadSimple, FilePdf, FileDoc, FileText, Sparkle, Lightning, Target, CheckCircle, ArrowRight, Brain } from "@phosphor-icons/react";
import { toast } from "sonner";
import { uploadResume } from "../lib/api";
import { setSession, setStoredProfile } from "../lib/session";

const FEATURES = [
  { Icon: Target,   title: "Resume-personalized",   desc: "Questions crafted from your actual stack, projects, and seniority." },
  { Icon: Lightning,title: "Hidden answer mode",    desc: "Reveal deep explanations only when you're ready — mimics a real interview." },
  { Icon: Sparkle,  title: "Always fresh",          desc: "Upload the same resume twice — get an entirely new question set every time." },
  { Icon: CheckCircle, title: "Adaptive feedback",  desc: "Claude evaluates your answer, suggests improvements, and adapts difficulty." },
];

const SAMPLE_STACK = ["Blazor", ".NET", "Azure", "SQL Server", "Microservices", "REST", "xUnit", "TDD", "React", "PostgreSQL", "Kubernetes"];

export default function Landing() {
  const nav = useNavigate();
  const [dragOver, setDragOver] = useState(false);
  const [uploading, setUploading] = useState(false);

  const onFiles = useCallback(async (files) => {
    const f = files?.[0];
    if (!f) return;
    const ok = /\.(pdf|docx|txt|md)$/i.test(f.name);
    if (!ok) { toast.error("Please upload a PDF, DOCX, or TXT file."); return; }

    setUploading(true);
    try {
      const profile = await uploadResume(f);
      setSession(profile.session_id);
      setStoredProfile(profile);
      toast.success("Resume analyzed. Welcome to your prep dashboard.");
      nav("/dashboard");
    } catch (e) {
      console.error(e);
      toast.error(e?.response?.data?.detail || "Failed to parse resume. Try a different file.");
    } finally {
      setUploading(false);
    }
  }, [nav]);

  return (
    <div className="relative overflow-hidden">
      {/* Hero */}
      <section className="relative bg-grid">
        <div className="absolute inset-0 bg-gradient-to-b from-transparent via-transparent to-zinc-950 pointer-events-none" />
        <div className="absolute -top-40 -right-40 w-[520px] h-[520px] rounded-full bg-blue-600/10 blur-[120px] pointer-events-none" />
        <div className="absolute top-20 -left-20 w-[380px] h-[380px] rounded-full bg-violet-600/5 blur-[100px] pointer-events-none" />

        <div className="relative px-6 md:px-12 lg:px-20 pt-16 md:pt-24 pb-8 max-w-7xl mx-auto">
          <div className="flex items-center gap-2 mb-8">
            <span className="text-[11px] font-mono uppercase tracking-[0.25em] text-blue-400 bg-blue-500/10 border border-blue-500/20 px-3 py-1.5 rounded-full flex items-center gap-2">
              <Brain size={12} weight="duotone" />
              Powered by Claude Sonnet 4.5
            </span>
          </div>

          <h1 className="font-heading font-black text-4xl sm:text-5xl lg:text-7xl tracking-tighter text-zinc-50 leading-[0.95]">
            Interview like you<br/>
            <span className="text-blue-500">already work there.</span>
          </h1>

          <p className="mt-6 text-lg md:text-xl text-zinc-400 leading-relaxed max-w-2xl">
            Upload your resume. Get deep, interview-realistic questions tuned to your exact stack, projects, and seniority — with hidden answers, real-world examples, and follow-ups a senior interviewer would actually ask.
          </p>

          {/* Drop zone */}
          <div
            data-testid="upload-resume-dropzone"
            onDragOver={(e) => { e.preventDefault(); setDragOver(true); }}
            onDragLeave={() => setDragOver(false)}
            onDrop={(e) => { e.preventDefault(); setDragOver(false); onFiles(e.dataTransfer.files); }}
            onClick={() => document.getElementById("file-input")?.click()}
            className={`mt-10 border-2 border-dashed rounded-2xl p-10 md:p-14 cursor-pointer transition-all group text-center
              ${dragOver ? "border-blue-500 bg-blue-500/5" : "border-zinc-800 hover:border-blue-500/50 bg-zinc-900/40 hover:bg-zinc-900/70"}
              ${uploading ? "pointer-events-none opacity-60" : ""}`}
          >
            <input
              id="file-input"
              type="file"
              accept=".pdf,.docx,.txt,.md"
              data-testid="file-input"
              className="hidden"
              onChange={(e) => onFiles(e.target.files)}
            />

            {uploading ? (
              <div className="flex flex-col items-center gap-4 py-4">
                <div className="w-14 h-14 rounded-full border-2 border-zinc-800 border-t-blue-500 animate-spin" />
                <p className="text-zinc-300 font-medium">Reading your resume &amp; building your profile…</p>
                <p className="text-xs text-zinc-500 font-mono">Claude is extracting skills, projects &amp; seniority</p>
              </div>
            ) : (
              <>
                <div className="inline-flex items-center justify-center w-16 h-16 rounded-2xl bg-zinc-900 border border-zinc-800 group-hover:border-blue-500/50 transition-colors mb-5">
                  <UploadSimple size={28} weight="duotone" className="text-blue-400" />
                </div>
                <h3 className="font-heading text-2xl font-semibold text-zinc-50 mb-2">
                  Drop your resume here
                </h3>
                <p className="text-zinc-400 text-sm mb-5">or click anywhere to browse — PDF, DOCX, or TXT (max 10MB)</p>
                <div className="flex items-center justify-center gap-3 text-zinc-500">
                  <span className="flex items-center gap-1.5 text-xs"><FilePdf size={16} weight="duotone" /> PDF</span>
                  <span className="flex items-center gap-1.5 text-xs"><FileDoc size={16} weight="duotone" /> DOCX</span>
                  <span className="flex items-center gap-1.5 text-xs"><FileText size={16} weight="duotone" /> TXT</span>
                </div>
              </>
            )}
          </div>

          <p className="mt-6 text-xs text-zinc-600 font-mono text-center">
            Upload the same resume twice — get a completely new question set. Your resume stays on our server; no account needed.
          </p>
        </div>
      </section>

      {/* Features */}
      <section className="px-6 md:px-12 lg:px-20 py-20 max-w-7xl mx-auto">
        <div className="flex flex-col gap-3 mb-12">
          <span className="text-[11px] font-mono uppercase tracking-[0.25em] text-zinc-500">Why Preply.ai</span>
          <h2 className="font-heading text-3xl md:text-4xl font-bold text-zinc-50 tracking-tight max-w-2xl">
            Built the way senior engineers actually interview.
          </h2>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-5 stagger">
          {FEATURES.map(({ Icon, title, desc }) => (
            <div key={title} className="bg-zinc-900 border border-zinc-800 rounded-xl p-6 hover:border-zinc-700 transition-colors">
              <div className="w-10 h-10 rounded-lg bg-blue-500/10 border border-blue-500/20 grid place-items-center mb-4">
                <Icon size={20} weight="duotone" className="text-blue-400" />
              </div>
              <h3 className="font-heading font-semibold text-zinc-50 mb-1.5">{title}</h3>
              <p className="text-sm text-zinc-400 leading-relaxed">{desc}</p>
            </div>
          ))}
        </div>
      </section>

      {/* Stack showcase */}
      <section className="px-6 md:px-12 lg:px-20 pb-24 max-w-7xl mx-auto">
        <div className="bg-zinc-900 border border-zinc-800 rounded-2xl p-8 md:p-12 relative overflow-hidden">
          <div className="absolute -top-20 -right-20 w-[280px] h-[280px] rounded-full bg-blue-600/10 blur-[80px]" />
          <div className="relative flex flex-col md:flex-row gap-8 items-start">
            <div className="flex-1">
              <span className="text-[11px] font-mono uppercase tracking-[0.25em] text-blue-400 mb-3 block">Tech-aware</span>
              <h2 className="font-heading text-2xl md:text-3xl font-bold text-zinc-50 tracking-tight mb-3">
                Covers every stack you work with.
              </h2>
              <p className="text-zinc-400 max-w-lg mb-6">
                From Blazor &amp; .NET to Microservices, System Design &amp; Cloud — get interview questions that feel like they came out of a top product-company loop.
              </p>
              <button
                onClick={() => document.getElementById("file-input")?.click()}
                data-testid="start-cta-btn"
                className="inline-flex items-center gap-2 bg-blue-600 hover:bg-blue-700 text-white font-medium rounded-md px-5 py-2.5 transition-colors"
              >
                Start your prep session
                <ArrowRight size={16} weight="bold" />
              </button>
            </div>
            <div className="flex-1 flex flex-wrap gap-2">
              {SAMPLE_STACK.map((t) => (
                <span key={t} className="font-mono text-xs text-zinc-300 bg-zinc-950 border border-zinc-800 px-3 py-1.5 rounded-md">
                  {t}
                </span>
              ))}
            </div>
          </div>
        </div>
      </section>
    </div>
  );
}
