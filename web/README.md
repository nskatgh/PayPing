# PayPing web app

Signed-in Progressive Web App for PayPing. It lives in this repository beside `mobile/` and talks to `https://api.payping.cimmple.com`. The public marketing site remains `https://payping.cimmple.com` and is not part of this repository.

The production host is `https://app.payping.cimmple.com`. Gmail refresh tokens stay on the server. The browser never calls Gmail, Pub/Sub, or PostgreSQL directly.

## Local run

1. Register a Firebase Web app on project `cimmple-upi-monitor`.
2. Copy `.env.example` to `.env` and fill the `VITE_FIREBASE_*` values, including the Web Push VAPID key when alerts are enabled.
3. Add `localhost` to Firebase Authentication authorized domains.
4. Start the API with CORS allowed for `http://localhost:5173`.
5. From `web/`:

```powershell
npm install
npm run dev
```

Open `http://localhost:5173`. Google sign-in is app login only. Gmail connect opens Google in the browser, then the API redirects back to `/gmail/connected`.

## Checks

```powershell
npm run typecheck
npm run build
```

## Production hosting

Serve `dist/` as a static SPA on `https://app.payping.cimmple.com` with fallback to `index.html`. The production build copies `public/web.config` into `dist/` so IIS rewrites routes such as `/gmail/connected` to the app. IIS URL Rewrite must be installed. Do not point the PWA at the marketing host. Keep the API, OAuth callback, and Pub/Sub webhook on `https://api.payping.cimmple.com`.

On iPhone and iPad, add PayPing to the Home Screen before enabling web push.
