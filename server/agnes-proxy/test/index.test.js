import test from "node:test";
import assert from "node:assert/strict";
import worker from "../src/index.js";

const env = { AGNES_API_KEY: "test-key" };
let ip = 0;
const post = (path, body, e = env, from = `10.0.0.${++ip}`) => worker.fetch(new Request(`https://proxy${path}`, {
  method: "POST", body: typeof body === "string" ? body : JSON.stringify(body), headers: { "CF-Connecting-IP": from },
}), e);

function mockAgnes(...replies) {
  const sent = [];
  globalThis.fetch = async (url, init) => {
    sent.push({ url, auth: init.headers.Authorization, body: JSON.parse(init.body) });
    const reply = replies.shift();
    return reply instanceof Response ? reply : Response.json({ choices: [{ message: reply }] });
  };
  return sent;
}
const tool = (component) => ({ id: "c1", type: "function", function: { name: "highlight_component", arguments: JSON.stringify({ component }) } });

test("answers directly and sends state, model, tool and key", async () => {
  const sent = mockAgnes({ content: "Stop the drive." });
  const response = await post("/assistant", { question: "What now?", machineState: '{"state":"READY"}' });
  assert.deepEqual(await response.json(), { answer: "Stop the drive.", highlight: "" });
  assert.equal(sent[0].url, "https://apihub.agnes-ai.com/v1/chat/completions");
  assert.equal(sent[0].auth, "Bearer test-key");
  assert.equal(sent[0].body.model, "agnes-2.5-flash");
  assert.equal(sent[0].body.tools.length, 1);
  assert.match(sent[0].body.messages[1].content, /"state":"READY"/);
});

test("tool-only reply makes a second call and returns the highlight", async () => {
  const sent = mockAgnes({ content: null, tool_calls: [tool("belt")] }, { content: "The belt is slipping." });
  assert.deepEqual(await (await post("/assistant", { question: "Why slow?" })).json(), { answer: "The belt is slipping.", highlight: "belt" });
  assert.equal(sent[1].body.messages.at(-1).role, "tool");
  assert.equal(sent[1].body.messages.at(-1).tool_call_id, "c1");
});

test("text plus tool needs one call; unknown components are dropped", async () => {
  let sent = mockAgnes({ content: "Use this.", tool_calls: [tool("power_lever")] });
  assert.equal((await (await post("/assistant", { question: "q" })).json()).highlight, "power_lever");
  assert.equal(sent.length, 1);
  mockAgnes({ content: "Hm.", tool_calls: [tool("reactor")] });
  assert.equal((await (await post("/assistant", { question: "q" })).json()).highlight, "");
});

test("debrief sends the report and hides reasoning", async () => {
  const sent = mockAgnes({ content: "<think>secret</think>Good isolation." });
  assert.equal((await (await post("/debrief", { report: '{"score":80}' })).json()).answer, "Good isolation.");
  assert.match(sent[0].body.messages[1].content, /"score":80/);
  assert.equal(sent[0].body.tools, undefined);
});

test("errors are clear and never leak upstream details", async () => {
  assert.equal((await post("/assistant", { question: "q" }, {})).status, 503);
  assert.equal((await post("/assistant", { question: " " })).status, 400);
  assert.equal((await post("/assistant", "nope")).status, 400);
  assert.equal((await post("/assistant", { question: "q", machineState: "x".repeat(20_000) })).status, 413);
  assert.equal((await post("/nothing", {})).status, 404);
  mockAgnes(new Response("bad key test-key", { status: 401 }));
  const rejected = await post("/assistant", { question: "q" });
  assert.equal(rejected.status, 502);
  assert.doesNotMatch(await rejected.text(), /test-key/);
});

test("limits one address to 15 requests a minute", async () => {
  mockAgnes(...Array.from({ length: 15 }, () => ({ content: "ok" })));
  for (let i = 0; i < 15; i++) assert.equal((await post("/assistant", { question: "q" }, env, "9.9.9.9")).status, 200);
  assert.equal((await post("/assistant", { question: "q" }, env, "9.9.9.9")).status, 429);
});

test("Vercel entry point serves the /api routes", async () => {
  const { GET, POST } = await import("../api/[route].js");
  process.env.AGNES_API_KEY = "test-key";
  mockAgnes({ content: "Turn the power lever." });
  assert.equal((await (await GET(new Request("https://proxy/api/health"))).json()).keyConfigured, true);
  const response = await POST(new Request("https://proxy/api/assistant", { method: "POST", headers: { "x-real-ip": "8.8.8.8" }, body: '{"question":"q"}' }));
  assert.deepEqual(await response.json(), { answer: "Turn the power lever.", highlight: "" });
});

test("a firewall block is reported as a hosting problem", async () => {
  globalThis.fetch = async () => new Response("error code: 1015\n", { status: 429 });
  const response = await post("/assistant", { question: "q" });
  assert.equal(response.status, 502);
  assert.match((await response.json()).error, /blocking this server/);
});
