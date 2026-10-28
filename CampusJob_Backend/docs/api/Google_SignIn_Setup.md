# Google sign-in for CampusJob Web

1. Create a Google OAuth client of type **Web application**. Add the exact frontend origin (for example `http://localhost:8443`) to **Authorized JavaScript origins**. This integration uses the Google Identity Services popup callback, with no server OAuth redirect callback.
2. Set `GoogleAuth:ClientId` in API configuration, user secrets, or `GoogleAuth__ClientId` in the environment. The checked-in value is a placeholder. The challenge endpoint returns the public client ID to FE so both sides use the same audience. No client secret is sent to FE.
3. Apply the migrations through `SeedAuthenticationRoles` to the intended MySQL database. This includes `AddGoogleSignInFields` and the four required authentication roles. Start MySQL and Redis. Challenges and continuation tickets require Redis and fail closed when it is unavailable.
4. Start BE with the `https` launch profile (`https://localhost:7087`). Start FE normally. Vite proxies `/api` to that HTTPS endpoint and reads `VITE_API_URL` from `.env.local` when overridden. Keep `VITE_API_BASE_URL` empty for this same-origin proxy setup. See the frontend `.env.example`.
5. For separate deployed FE/API origins, configure `Cors:AllowedOrigins` with exact frontend origins. Use HTTPS and the same site for FE and API because auth cookies use `SameSite=Strict`.

## HTTP contract

- `POST /api/auth/google/challenge`: returns `clientId`, `nonce`, `expiresAtUtc`; sets `__Host-cjs_google` as a Secure, HttpOnly host cookie.
- GIS renders its official button with this client ID and nonce. Its credential callback sends `POST /api/auth/google/login` with `{ "idToken": "..." }`, including cookies.
- The server verifies Google claims, consumes the browser-bound nonce once, and looks up the immutable Google `sub`.
- A returning active account receives `{ "status": "AUTHENTICATED", "session": { "accessToken": "...", "expiresInSeconds": 900, "user": { ... } } }` and the normal `__Host-cjs_rt` refresh cookie. Refresh tokens are not included in the web JSON response.
- New identities receive `REGISTER_REQUIRED` and a short-lived browser-bound ticket. FE collects full name and terms consent, then posts them with the ticket to `/api/auth/google/complete`. Public Google signup creates a JOBSEEKER and hidden profile, matching the existing student registration UI. Existing recruiter/manager/admin roles always come from the database.
- A matching local email receives `LINK_REQUIRED`. Completing it requires the current CampusJob password, account activation and the existing login-attempt checks. The ticket is consumed once and a conditional SQL update prevents overwriting another Google association.
- Third-party Google email addresses outside Gmail/Google Workspace still go through the existing email OTP process before login. FE handles `VERIFY_EMAIL`, OTP verification and resend, then asks the user to select Google again.
- Invalid/expired credentials never create a demo session. Anonymous Google endpoints are excluded from the Axios automatic refresh retry.

## Verification

If `/api/auth/google/challenge` returns error `1031`, verify Redis is running first. This endpoint only creates a Redis nonce; it does not call Google. With Docker Desktop running, start the project's Redis service from `CampusJob_Backend` with `docker compose up -d redis`, then check `docker exec campusjob-redis redis-cli ping` (expected `PONG`). A backend running on the host uses `localhost:6379`; a backend inside Compose uses `redis:6379`. Google nonce/ticket storage requires a working Redis connection.

Use the backend `GoogleAuthEndpointTests` for HTTP contracts, local JWT/session issuance, browser binding, replay rejection, linking, signup, OTP and CORS behavior. These tests stub Google and Redis; a real Google account and running MySQL/Redis are still required for a provider end-to-end test.
