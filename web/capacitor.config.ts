import type { CapacitorConfig } from '@capacitor/cli';

const config: CapacitorConfig = {
  // Never change this: Android would treat it as a different app, with none of the saved progress.
  appId: 'com.dailytrivia.app',
  appName: 'Daily Trivia',
  webDir: 'dist/mobile/browser',
  plugins: {
    // The owl silhouette shown in the status bar for reminders.
    LocalNotifications: { smallIcon: 'ic_stat_owl', iconColor: '#5B3BD6' },
  },
};

export default config;
