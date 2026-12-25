# PayPing native app

React Native + TypeScript app for PayPing. It talks to `https://api.payping.cimmple.com` and uses Firebase for Google sign-in and push. It never stores Gmail refresh tokens and never calls Gmail, Pub/Sub, or PostgreSQL directly.

The public website remains `https://payping.cimmple.com` and is not part of this repository.

Android package name and iOS bundle ID: `com.cimmple.payping`.

## Firebase files

Copy the Firebase client files from your private docs folder. Do not commit them.

```powershell
Copy-Item "C:\Narinder\PayPing Docs\google-services.json" "android\app\google-services.json"
Copy-Item "C:\Narinder\PayPing Docs\GoogleService-Info.plist" "ios\PayPing\GoogleService-Info.plist"
```

Google Sign-In on Android also needs the debug SHA-1 registered on the Firebase Android app. After adding SHA-1, download `google-services.json` again.

```powershell
cd android
.\gradlew signingReport
```

Use the `SHA1` from the `debug` variant.

## Run

From `mobile/`:

```powershell
npm install
npm start
```

In another terminal:

```powershell
npm run android
```

iOS builds need a Mac, Xcode, and `pod install` in `ios/`.

The app uses the live API at `https://api.payping.cimmple.com`. Google sign-in is app login only. Gmail connect opens the system browser, then the app polls `GET /api/v1/gmail/connection`.

## Checks

```powershell
npm test
npm run typecheck
npm run lint
```

Provenance in the UI is **Detected from bank email**. Dashboard totals are detected/imported amounts, not balances.
