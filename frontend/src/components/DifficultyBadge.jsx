const MAP = {
  Easy:   "bg-emerald-500/10 text-emerald-400 border-emerald-500/20",
  Medium: "bg-amber-500/10 text-amber-400 border-amber-500/20",
  Hard:   "bg-orange-500/10 text-orange-400 border-orange-500/20",
  Expert: "bg-red-500/10 text-red-400 border-red-500/20",
};

export const DifficultyBadge = ({ value }) => (
  <span
    data-testid={`difficulty-${(value || "medium").toLowerCase()}`}
    className={`border px-2.5 py-0.5 rounded-full text-[10px] font-semibold uppercase tracking-[0.15em] ${MAP[value] || MAP.Medium}`}
  >
    {value || "Medium"}
  </span>
);

export const CategoryBadge = ({ value }) => (
  <span className="bg-zinc-800/80 text-zinc-300 border border-zinc-700 px-2.5 py-0.5 rounded-md text-[10px] font-semibold uppercase tracking-wider">
    {value || "Mixed"}
  </span>
);
