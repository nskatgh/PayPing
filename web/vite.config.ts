import { writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv, type Connect, type Plugin } from 'vite';

function firebaseMessagingWorker(mode: string): Plugin {
  const buildSource = (env: Record<string, string>) => {
    const config = {
      apiKey: env.VITE_FIREBASE_API_KEY || '',
      authDomain: env.VITE_FIREBASE_AUTH_DOMAIN || 'cimmple-upi-monitor.firebaseapp.com',
      projectId: env.VITE_FIREBASE_PROJECT_ID || 'cimmple-upi-monitor',
      appId: env.VITE_FIREBASE_APP_ID || '',
      messagingSenderId: env.VITE_FIREBASE_MESSAGING_SENDER_ID || '',
    };
    return `/* PayPing Firebase messaging worker. Does not cache API or transaction data. */
importScripts('https://www.gstatic.com/firebasejs/11.10.0/firebase-app-compat.js');
importScripts('https://www.gstatic.com/firebasejs/11.10.0/firebase-messaging-compat.js');
firebase.initializeApp(${JSON.stringify(config)});
const messaging = firebase.messaging();
messaging.onBackgroundMessage(payload => {
  const title = payload.notification?.title || payload.data?.title || 'PayPing';
  const body = payload.notification?.body || payload.data?.body || 'Bank transaction detected from email';
  const transactionId = payload.data?.transactionId;
  const url = transactionId ? '/transactions/' + transactionId : '/';
  self.registration.showNotification(title, {
    body,
    icon: '/payping-logo.png',
    data: { url, transactionId }
  });
});
self.addEventListener('notificationclick', event => {
  event.notification.close();
  const url = event.notification.data?.url || '/';
  event.waitUntil(self.clients.openWindow(url));
});
`;
  };

  const writeWorker = (targetDir: string, source: string) => {
    writeFileSync(resolve(targetDir, 'firebase-messaging-sw.js'), source);
  };

  const serveWorker = (middlewares: Connect.Server, getSource: () => string) => {
    middlewares.use((req, res, next) => {
      const path = req.url?.split('?')[0];
      if (path !== '/firebase-messaging-sw.js') {
        next();
        return;
      }
      res.setHeader('Content-Type', 'text/javascript; charset=utf-8');
      res.setHeader('Cache-Control', 'no-cache');
      res.setHeader('Service-Worker-Allowed', '/');
      res.end(getSource());
    });
  };

  return {
    name: 'payping-firebase-messaging-sw',
    configureServer(server) {
      const source = buildSource(loadEnv(mode, process.cwd(), ''));
      writeWorker(resolve(process.cwd(), 'public'), source);
      serveWorker(server.middlewares, () => source);
    },
    configurePreviewServer(server) {
      const source = buildSource(loadEnv(mode, process.cwd(), ''));
      serveWorker(server.middlewares, () => source);
    },
    closeBundle() {
      writeWorker(resolve(process.cwd(), 'dist'), buildSource(loadEnv(mode, process.cwd(), '')));
    },
  };
}

export default defineConfig(({ mode }) => ({
  plugins: [react(), firebaseMessagingWorker(mode)],
  server: {
    port: 5173,
  },
}));
