import { useState } from "react";
import { CaretDown, CaretUp, Lightbulb, Warning, Chats, Code } from "@phosphor-icons/react";
import { DifficultyBadge, CategoryBadge } from "./DifficultyBadge";

export default function QuestionCard({ q, index }) {
  const [open, setOpen] = useState(false);

  return (
    <article
      data-testid={`question-card-${index}`}
      className="bg-zinc-900 border border-zinc-800 rounded-2xl overflow-hidden hover:border-zinc-700 transition-all"
    >
      <div className="p-6 md:p-7">
        <div className="flex items-center gap-2 mb-4 flex-wrap">
          <span className="font-mono text-[10px] text-zinc-500 tracking-widest">Q{String(index + 1).padStart(2, "0")}</span>
          <DifficultyBadge value={q.difficulty} />
          <CategoryBadge value={q.category} />
          {q.technology && (
            <span className="text-[10px] font-mono text-blue-400 bg-blue-500/10 border border-blue-500/20 px-2 py-0.5 rounded">
              {q.technology}
            </span>
          )}
        </div>

        <h3 className="font-heading text-xl md:text-2xl font-semibold text-zinc-50 leading-snug tracking-tight mb-4">
          {q.question}
        </h3>

        <div className="flex items-start gap-2 p-4 bg-zinc-950/60 border border-zinc-800 rounded-lg">
          <Lightbulb size={18} weight="duotone" className="text-amber-400 mt-0.5 shrink-0" />
          <div>
            <div className="text-[10px] font-mono uppercase tracking-wider text-zinc-500 mb-1">Answer Summary</div>
            <p className="text-sm text-zinc-300 leading-relaxed">{q.answer_summary}</p>
          </div>
        </div>

        <button
          onClick={() => setOpen(!open)}
          data-testid={`reveal-answer-toggle-${index}`}
          className="mt-4 w-full flex items-center justify-between p-4 bg-zinc-950 border border-zinc-800 rounded-lg hover:border-blue-500/40 hover:bg-zinc-950/70 transition-colors group"
        >
          <span className="flex items-center gap-2 text-sm font-medium text-zinc-200">
            <Code size={16} weight="duotone" className="text-blue-400" />
            {open ? "Hide Detailed Answer" : "Show Detailed Answer"}
          </span>
          {open ? (
            <CaretUp size={16} weight="bold" className="text-zinc-400" />
          ) : (
            <CaretDown size={16} weight="bold" className="text-zinc-400 group-hover:text-blue-400 transition-colors" />
          )}
        </button>

        {open && (
          <div className="reveal-enter mt-0 p-6 bg-zinc-950 border-x border-b border-zinc-800 rounded-b-lg -translate-y-[1px] text-zinc-300 space-y-5">
            <section>
              <div className="text-[10px] font-mono uppercase tracking-wider text-zinc-500 mb-2">Detailed Answer</div>
              <p className="text-sm leading-relaxed whitespace-pre-line">{q.detailed_answer}</p>
            </section>

            {q.example && (
              <section>
                <div className="text-[10px] font-mono uppercase tracking-wider text-zinc-500 mb-2">Real-World Example</div>
                <div className="text-sm leading-relaxed bg-zinc-900/60 border border-zinc-800 rounded-md p-3 text-zinc-300 whitespace-pre-line">
                  {q.example}
                </div>
              </section>
            )}

            {q.follow_ups?.length > 0 && (
              <section>
                <div className="flex items-center gap-1.5 text-[10px] font-mono uppercase tracking-wider text-zinc-500 mb-2">
                  <Chats size={12} weight="duotone" /> Follow-up Questions
                </div>
                <ul className="space-y-1.5">
                  {q.follow_ups.map((f, i) => (
                    <li key={i} className="text-sm text-zinc-300 flex gap-2">
                      <span className="text-blue-500 shrink-0">›</span>{f}
                    </li>
                  ))}
                </ul>
              </section>
            )}

            {q.common_mistakes?.length > 0 && (
              <section>
                <div className="flex items-center gap-1.5 text-[10px] font-mono uppercase tracking-wider text-zinc-500 mb-2">
                  <Warning size={12} weight="duotone" /> Common Mistakes
                </div>
                <ul className="space-y-1.5">
                  {q.common_mistakes.map((m, i) => (
                    <li key={i} className="text-sm text-zinc-400 flex gap-2">
                      <span className="text-red-500 shrink-0">×</span>{m}
                    </li>
                  ))}
                </ul>
              </section>
            )}
          </div>
        )}
      </div>
    </article>
  );
}
