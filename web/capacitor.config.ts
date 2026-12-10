import type { CapacitorConfig } from '@capacitor/cli';

const config: CapacitorConfig = {
  // Never change this: Android would treat it as a different app, with none of the saved progress.
  appId: 'com.dailytrivia.app',
  appName: 'Daily Trivia',
  webDir: 'dist/mobile/browser',
};

export default config;
