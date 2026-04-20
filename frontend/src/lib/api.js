import axios from "axios";

const BACKEND_URL = process.env.REACT_APP_BACKEND_URL;
export const API = `${BACKEND_URL}/api`;

export const uploadResume = async (file) => {
  const fd = new FormData();
  fd.append("file", file);
  const { data } = await axios.post(`${API}/upload-resume`, fd, {
    headers: { "Content-Type": "multipart/form-data" },
    timeout: 120000,
  });
  return data;
};

export const getProfile = async (sid) => (await axios.get(`${API}/profile/${sid}`)).data;

export const generateQuestions = async (payload) =>
  (await axios.post(`${API}/generate-questions`, payload, { timeout: 300000 })).data;

export const evaluateAnswer = async (payload) =>
  (await axios.post(`${API}/evaluate-answer`, payload, { timeout: 180000 })).data;

export const getProgress = async (sid) => (await axios.get(`${API}/progress/${sid}`)).data;

export const exportPack = async ({ session_id, format, questions, title }) => {
  const res = await axios.post(
    `${API}/export`,
    { session_id, format, questions, title },
    { responseType: "blob", timeout: 60000 }
  );
  const blob = new Blob([res.data]);
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = `interview-pack.${format}`;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
};
