# PayPing native app

The React Native + TypeScript app will live in this folder.

It talks to `https://api.payping.cimmple.com` and uses Firebase for sign-in and push. It must not store Gmail refresh tokens or call Gmail, Pub/Sub, or PostgreSQL directly.

The public website remains `https://payping.cimmple.com` and is not part of this repository.

App scaffolding starts in Milestone 12, after the authenticated API exists.
