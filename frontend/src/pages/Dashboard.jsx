import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { Stack, GraduationCap, Briefcase, Cloud, Database, Wrench, Buildings, TestTube, Target, TrendUp, TrendDown, Lightbulb, ArrowRight, Microphone, Cards } from "@phosphor-icons/react";
import { getSession, getStoredProfile, setStoredProfile } from "../lib/session";
import { getProfile, getProgress } from "../lib/api";

const SectionCard = ({ title, icon: Icon, items, accent = "zinc", testid }) => {
  if (!items?.length) return null;
  const accentClasses = {
    zinc:    "text-zinc-400",
    blue:    "text-blue-400",
    emerald: "text-emerald-400",
    amber:   "text-amber-400",
    violet:  "text-violet-400",
    rose:    "text-rose-400",
  };
  return (
    <div data-testid={testid} className="bg-zinc-900 border border-zinc-800 rounded-xl p-5">
      <div className="flex items-center gap-2 mb-3">
        <Icon size={16} weight="duotone" className={accentClasses[accent]} />
        <span className="text-[10px] font-mono uppercase tracking-[0.2em] text-zinc-500">{title}</span>
      </div>
      <div className="flex flex-wrap gap-1.5">
        {items.map((i, idx) => (
          <span key={idx} className="font-mono text-xs text-zinc-300 bg-zinc-950 border border-zinc-800 px-2.5 py-1 rounded-md">
            {typeof i === "string" ? i : i?.name || JSON.stringify(i)}
          </span>
        ))}
      </div>
    </div>
  );
};

export default function Dashboard() {
  const nav = useNavigate();
  const [profile, setProfile] = useState(getStoredProfile());
  const [progress, setProgress] = useState(null);

  useEffect(() => {
    const sid = getSession();
    if (!sid) { nav("/"); return; }
    (async () => {
      try {
        const p = await getProfile(sid);
        setProfile(p);
        setStoredProfile(p);
      } catch { /* fall back to stored */ }
      try {
        const pr = await getProgress(sid);
        setProgress(pr);
      } catch {}
    })();
  }, [nav]);

  if (!profile) {
    return (
      <div className="p-20 text-center text-zinc-500 font-mono text-sm">Loading profile…</div>
    );
  }

  const level = profile.experience_level || "Entry";
  const levelColor = { Entry: "text-emerald-400", Mid: "text-blue-400", Senior: "text-amber-400", "Staff+": "text-rose-400" }[level] || "text-zinc-300";

  return (
    <div className="px-6 md:px-12 lg:px-20 py-10 max-w-7xl mx-auto stagger">
      {/* Header */}
      <div className="flex flex-col md:flex-row md:items-end md:justify-between gap-5 mb-10">
        <div>
          <span className="text-[11px] font-mono uppercase tracking-[0.25em] text-zinc-500">Candidate profile</span>
          <h1 className="font-heading text-4xl md:text-5xl font-black tracking-tighter text-zinc-50 mt-1">
            {profile.target_role || "Your interview dashboard"}
          </h1>
          <p className="text-zinc-400 mt-2 max-w-2xl">{profile.summary || "Profile built from your resume."}</p>
        </div>
        <div className="flex gap-2">
          <button
            onClick={() => nav("/practice")}
            data-testid="go-practice-btn"
            className="flex items-center gap-2 bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 text-zinc-50 rounded-md px-4 py-2.5 text-sm font-medium transition-colors"
          >
            <Cards size={16} weight="duotone" /> Practice Mode
          </button>
          <button
            onClick={() => nav("/interview")}
            data-testid="go-interview-btn"
            className="flex items-center gap-2 bg-blue-600 hover:bg-blue-700 text-white rounded-md px-4 py-2.5 text-sm font-medium transition-colors"
          >
            <Microphone size={16} weight="duotone" /> Start Mock Interview
          </button>
        </div>
      </div>

      {/* Stat row */}
      <div className="grid grid-cols-2 md:grid-cols-4 gap-4 mb-8">
        <StatCard label="Experience" value={`${profile.years_of_experience ?? 0} yrs`} sub={level} subClass={levelColor} icon={GraduationCap} testid="stat-experience" />
        <StatCard label="Attempts" value={progress?.total_attempts ?? 0} sub="questions answered" icon={Target} testid="stat-attempts" />
        <StatCard label="Avg Score" value={progress?.average_score ? `${progress.average_score}%` : "—"} sub="across attempts" icon={TrendUp} testid="stat-avg-score" />
        <StatCard label="Accuracy" value={progress?.accuracy != null ? `${progress.accuracy}%` : "—"} sub="excellent+good" icon={TrendUp} testid="stat-accuracy" />
      </div>

      {/* Skills bento */}
      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
        <SectionCard testid="skills-languages" title="Languages" icon={Stack}     items={profile.programming_languages} accent="blue" />
        <SectionCard testid="skills-frameworks" title="Frameworks" icon={Buildings} items={profile.frameworks} accent="violet" />
        <SectionCard testid="skills-cloud" title="Cloud" icon={Cloud}          items={profile.cloud_technologies} accent="emerald" />
        <SectionCard testid="skills-databases" title="Databases" icon={Database}   items={profile.databases} accent="amber" />
        <SectionCard testid="skills-tools" title="Tools" icon={Wrench}        items={profile.tools} accent="zinc" />
        <SectionCard testid="skills-architecture" title="Architecture" icon={Briefcase} items={profile.architecture_patterns} accent="rose" />
        <SectionCard testid="skills-testing" title="Testing" icon={TestTube}     items={profile.testing_frameworks} accent="emerald" />
      </div>

      {/* Strength / Weak */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-5 mt-5">
        <InsightCard testid="insight-strengths" title="Strength areas" icon={TrendUp}   tone="emerald" items={profile.strength_areas} />
        <InsightCard testid="insight-weak"      title="Weak areas"     icon={TrendDown} tone="rose"    items={profile.weak_areas} />
        <InsightCard testid="insight-recommend" title="Recommended revisions" icon={Lightbulb} tone="amber" items={profile.recommended_topics} />
      </div>

      {/* Projects */}
      {profile.projects?.length > 0 && (
        <div className="mt-8">
          <div className="flex items-center gap-2 mb-4">
            <span className="text-[10px] font-mono uppercase tracking-[0.25em] text-zinc-500">Projects detected</span>
          </div>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {profile.projects.map((p, i) => (
              <div key={i} data-testid={`project-${i}`} className="bg-zinc-900 border border-zinc-800 rounded-xl p-5">
                <h4 className="font-heading font-semibold text-zinc-50 mb-1">{p.name || `Project ${i + 1}`}</h4>
                <p className="text-sm text-zinc-400 leading-relaxed">{p.description}</p>
                {p.tech?.length > 0 && (
                  <div className="flex flex-wrap gap-1.5 mt-3">
                    {p.tech.map((t, j) => (
                      <span key={j} className="font-mono text-[10px] text-blue-400 bg-blue-500/10 border border-blue-500/20 px-2 py-0.5 rounded">
                        {t}
                      </span>
                    ))}
                  </div>
                )}
              </div>
            ))}
          </div>
        </div>
      )}

      {/* CTA */}
      <div className="mt-12 bg-gradient-to-br from-blue-600/10 via-zinc-900 to-zinc-900 border border-blue-500/20 rounded-2xl p-8 md:p-10 flex flex-col md:flex-row md:items-center md:justify-between gap-4">
        <div>
          <h3 className="font-heading text-2xl font-bold text-zinc-50 tracking-tight">Ready to simulate a real interview?</h3>
          <p className="text-zinc-400 mt-1">We'll ask one question at a time, evaluate your answer, and adapt.</p>
        </div>
        <button
          onClick={() => nav("/interview")}
          data-testid="cta-start-interview-btn"
          className="flex items-center gap-2 bg-blue-600 hover:bg-blue-700 text-white font-medium rounded-md px-5 py-3 transition-colors"
        >
          Start Mock Interview <ArrowRight size={16} weight="bold" />
        </button>
      </div>
    </div>
  );
}

function StatCard({ label, value, sub, subClass = "text-zinc-500", icon: Icon, testid }) {
  return (
    <div data-testid={testid} className="bg-zinc-900 border border-zinc-800 rounded-xl p-5">
      <div className="flex items-center justify-between mb-2">
        <span className="text-[10px] font-mono uppercase tracking-[0.2em] text-zinc-500">{label}</span>
        <Icon size={16} weight="duotone" className="text-zinc-500" />
      </div>
      <div className="font-heading text-3xl font-black text-zinc-50">{value}</div>
      <div className={`text-xs mt-1 ${subClass}`}>{sub}</div>
    </div>
  );
}

function InsightCard({ title, icon: Icon, tone, items, testid }) {
  const toneMap = {
    emerald: "text-emerald-400 border-emerald-500/20 bg-emerald-500/5",
    rose:    "text-rose-400 border-rose-500/20 bg-rose-500/5",
    amber:   "text-amber-400 border-amber-500/20 bg-amber-500/5",
  };
  return (
    <div data-testid={testid} className={`border rounded-xl p-5 ${toneMap[tone]}`}>
      <div className="flex items-center gap-2 mb-3">
        <Icon size={16} weight="duotone" className={toneMap[tone].split(" ")[0]} />
        <span className="text-[10px] font-mono uppercase tracking-[0.2em] text-zinc-400">{title}</span>
      </div>
      {items?.length > 0 ? (
        <ul className="space-y-1.5">
          {items.map((t, i) => (
            <li key={i} className="text-sm text-zinc-200">• {t}</li>
          ))}
        </ul>
      ) : (
        <p className="text-sm text-zinc-500">No data yet.</p>
      )}
    </div>
  );
}
