# TwinSight Agnes AI proxy

A small server that connects the Unity app to Agnes AI. The API key stays here and is never shipped in the app.

| Route | Purpose |
| --- | --- |
| `POST /assistant` | Answers a question using the live machine state in one Agnes call. The first line of the reply names the part to point at (`PART: belt`), which Unity shows with a floating arrow. |
| `POST /debrief` | Coaches the trainee after a scored exercise. |
| `GET /health` | Shows whether the key is set. |

## Deploy to Vercel

Do not deploy to Cloudflare Workers for now. On 2026-12-11 the firewall in front of Agnes AI refused every request from our Worker (`error code: 1015`), while the same address worked from a PC.

1. Create an API key at <https://platform.agnes-ai.com/>.
2. From this folder, run:
   ```
   npx vercel login
   npx vercel link
   npx vercel env add AGNES_API_KEY production
   npx vercel --prod
   ```
   Type `AGNES_API_KEY` exactly as shown. Paste the key only when the third command asks for the value.
3. In Unity, select `Assets/TwinSight/Resources/AgnesSettings` and set **Proxy Url** to the production address followed by `/api`, for example `https://NAME.vercel.app/api`.
4. Open `https://NAME.vercel.app/api/health` to check that `keyConfigured` is `true`.

Run the tests with `npm test`. They use a fake Agnes server, so no key is needed.

The proxy is public and its rate limit is basic. Add host-level rate limiting before sharing the app widely.
