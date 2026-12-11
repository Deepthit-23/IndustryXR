// Vercel entry point: /api/assistant, /api/debrief and /api/health.
import proxy from "../src/index.js";

const handle = (request) => proxy.fetch(request, { ...process.env, CLIENT_IP_HEADER: "x-real-ip" });

export const GET = handle;
export const POST = handle;
