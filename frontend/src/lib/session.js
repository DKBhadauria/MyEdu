const KEY = "prep_session_id";
const PROFILE_KEY = "prep_profile";
const QS_KEY = "prep_questions";

export const setSession = (id) => localStorage.setItem(KEY, id);
export const getSession = () => localStorage.getItem(KEY);
export const clearSession = () => {
  localStorage.removeItem(KEY);
  localStorage.removeItem(PROFILE_KEY);
  localStorage.removeItem(QS_KEY);
};

export const setStoredProfile = (p) => localStorage.setItem(PROFILE_KEY, JSON.stringify(p));
export const getStoredProfile = () => {
  try { return JSON.parse(localStorage.getItem(PROFILE_KEY) || "null"); } catch { return null; }
};

export const setStoredQuestions = (q) => localStorage.setItem(QS_KEY, JSON.stringify(q));
export const getStoredQuestions = () => {
  try { return JSON.parse(localStorage.getItem(QS_KEY) || "[]"); } catch { return []; }
};
