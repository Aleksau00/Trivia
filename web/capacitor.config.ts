import type { CapacitorConfig } from '@capacitor/cli';

// Run `CAP_ENV=production npx cap sync` for release builds (Phase 2).
const isProduction = process.env['CAP_ENV'] === 'production';

const config: CapacitorConfig = {
  // Permanent once published on Google Play: confirm before the first upload (PRD Â§20, O1).
  appId: 'com.dailytrivia.app',
  appName: 'Daily Trivia',
  webDir: 'dist/mobile/browser',
  android: {
    // Dev builds call the local API over plain HTTP (http://10.0.2.2:5080) from the https://localhost WebView.
    allowMixedContent: !isProduction,
  },
};

export default config;
