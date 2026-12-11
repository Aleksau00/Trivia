import { Injectable } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { Directory, Encoding, Filesystem } from '@capacitor/filesystem';
import { Share } from '@capacitor/share';

/** Hands text and backup files to the rest of the phone. */
@Injectable({ providedIn: 'root' })
export class ShareService {
  /** Opens the share sheet; in a browser, copies instead. Returns what happened. */
  async text(text: string): Promise<'shared' | 'copied' | 'failed'> {
    try {
      if (Capacitor.isNativePlatform()) {
        await Share.share({ text });
        return 'shared';
      }
      await navigator.clipboard.writeText(text);
      return 'copied';
    } catch {
      // Includes closing the share sheet without choosing anything.
      return 'failed';
    }
  }

  /** Offers a file to save or send; in a browser, downloads it. */
  async file(name: string, contents: string): Promise<boolean> {
    try {
      if (Capacitor.isNativePlatform()) {
        const { uri } = await Filesystem.writeFile({
          path: name,
          data: contents,
          directory: Directory.Cache,
          encoding: Encoding.UTF8,
        });
        await Share.share({ files: [uri] });
      } else {
        const link = document.createElement('a');
        link.href = URL.createObjectURL(new Blob([contents], { type: 'application/json' }));
        link.download = name;
        link.click();
        URL.revokeObjectURL(link.href);
      }
      return true;
    } catch {
      return false;
    }
  }
}
