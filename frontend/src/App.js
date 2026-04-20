import "@/App.css";
import { BrowserRouter, Routes, Route, Navigate } from "react-router-dom";
import { Toaster } from "sonner";
import Header from "./components/Header";
import Landing from "./pages/Landing";
import Dashboard from "./pages/Dashboard";
import Practice from "./pages/Practice";
import Interview from "./pages/Interview";
import { getSession } from "./lib/session";

function Protected({ children }) {
  const sid = getSession();
  if (!sid) return <Navigate to="/" replace />;
  return children;
}

export default function App() {
  return (
    <div className="App dark min-h-screen bg-zinc-950 text-zinc-100">
      <BrowserRouter>
        <Header />
        <main>
          <Routes>
            <Route path="/" element={<Landing />} />
            <Route path="/dashboard" element={<Protected><Dashboard /></Protected>} />
            <Route path="/practice"  element={<Protected><Practice  /></Protected>} />
            <Route path="/interview" element={<Protected><Interview /></Protected>} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </main>
        <footer className="mt-20 border-t border-zinc-900 py-8">
          <div className="max-w-7xl mx-auto px-6 md:px-12 lg:px-20 text-xs text-zinc-600 font-mono flex items-center justify-between">
            <span>© 2026 Preply.ai — crafted for serious engineers.</span>
            <span>Claude Sonnet 4.5 · zero account friction</span>
          </div>
        </footer>
      </BrowserRouter>
      <Toaster
        theme="dark"
        position="top-right"
        toastOptions={{
          style: {
            background: "#18181b",
            border: "1px solid #27272a",
            color: "#fafafa",
            fontFamily: "'IBM Plex Sans', system-ui",
          },
        }}
      />
    </div>
  );
}
