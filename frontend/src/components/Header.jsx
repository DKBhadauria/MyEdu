import { Link, NavLink, useNavigate } from "react-router-dom";
import { Brain, House, ChartBar, Cards, Microphone, SignOut } from "@phosphor-icons/react";
import { clearSession, getSession } from "../lib/session";

const navItems = [
  { to: "/dashboard", label: "Dashboard", Icon: ChartBar, testid: "nav-dashboard" },
  { to: "/practice",  label: "Practice",  Icon: Cards,    testid: "nav-practice"  },
  { to: "/interview", label: "Mock Interview", Icon: Microphone, testid: "nav-interview" },
];

export default function Header() {
  const nav = useNavigate();
  const sid = getSession();

  const onReset = () => {
    clearSession();
    nav("/");
  };

  return (
    <header className="sticky top-0 z-50 backdrop-blur-xl bg-zinc-950/75 border-b border-white/5">
      <div className="px-6 md:px-12 lg:px-20 h-16 flex items-center justify-between">
        <Link to="/" className="flex items-center gap-2.5 group" data-testid="brand-link">
          <div className="relative">
            <div className="absolute inset-0 bg-blue-500/30 blur-md rounded-lg" />
            <div className="relative w-9 h-9 rounded-lg bg-gradient-to-br from-blue-500 to-blue-700 grid place-items-center">
              <Brain size={20} weight="duotone" className="text-white" />
            </div>
          </div>
          <div className="flex flex-col leading-none">
            <span className="font-heading font-black text-lg tracking-tight text-zinc-50">Preply<span className="text-blue-500">.ai</span></span>
            <span className="text-[10px] uppercase tracking-[0.2em] text-zinc-500 font-mono mt-0.5">interview prep OS</span>
            <span className="powered-by-badge mt-1.5" data-testid="powered-by-badge">Powered By DK Bhadauria</span>
          </div>
        </Link>

        {sid && (
          <nav className="hidden md:flex items-center gap-1" data-testid="main-nav">
            {navItems.map(({ to, label, Icon, testid }) => (
              <NavLink
                key={to}
                to={to}
                data-testid={testid}
                className={({ isActive }) =>
                  `flex items-center gap-2 px-4 py-2 rounded-md text-sm font-medium transition-colors ${
                    isActive
                      ? "bg-zinc-800/80 text-zinc-50"
                      : "text-zinc-400 hover:text-zinc-50 hover:bg-zinc-800/50"
                  }`
                }
              >
                <Icon size={16} weight="duotone" />
                {label}
              </NavLink>
            ))}
          </nav>
        )}

        <div className="flex items-center gap-2">
          {sid ? (
            <button
              onClick={onReset}
              data-testid="reset-session-btn"
              className="flex items-center gap-1.5 text-xs text-zinc-400 hover:text-red-400 transition-colors px-3 py-2 rounded-md hover:bg-zinc-900"
            >
              <SignOut size={14} weight="duotone" />
              New Resume
            </button>
          ) : (
            <Link to="/" className="flex items-center gap-1.5 text-sm text-zinc-400 hover:text-zinc-50" data-testid="home-link">
              <House size={16} weight="duotone" />
              Home
            </Link>
          )}
        </div>
      </div>
    </header>
  );
}
