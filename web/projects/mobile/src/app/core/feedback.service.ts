import { inject, Injectable } from '@angular/core';
import { Haptics, ImpactStyle, NotificationType } from '@capacitor/haptics';
import { GameService } from '../game/game.service';

export type Cue = 'tap' | 'correct' | 'wrong' | 'tick' | 'celebrate';

/** One note: pitch in Hz, when it starts and how long it lasts, in seconds. */
type Note = [pitch: number, start: number, length: number];

/** The sounds are made here rather than shipped as files, so they are free and tiny (docs/design.md §7). */
const SOUNDS: Record<Cue, { wave: OscillatorType; volume: number; notes: Note[] }> = {
  tap: { wave: 'triangle', volume: 0.08, notes: [[520, 0, 0.06]] },
  correct: {
    wave: 'triangle',
    volume: 0.14,
    notes: [
      [523, 0, 0.12],
      [659, 0.08, 0.12],
      [784, 0.16, 0.22],
    ],
  },
  // Soft and friendly, never a buzzer.
  wrong: {
    wave: 'sine',
    volume: 0.12,
    notes: [
      [330, 0, 0.16],
      [262, 0.13, 0.26],
    ],
  },
  tick: { wave: 'sine', volume: 0.06, notes: [[880, 0, 0.05]] },
  celebrate: {
    wave: 'triangle',
    volume: 0.14,
    notes: [
      [523, 0, 0.12],
      [659, 0.1, 0.12],
      [784, 0.2, 0.12],
      [1047, 0.3, 0.4],
    ],
  },
};

/** Sounds and vibration, both switched off by the one setting in Profile. */
@Injectable({ providedIn: 'root' })
export class FeedbackService {
  private readonly game = inject(GameService);
  private audio: AudioContext | null = null;

  play(cue: Cue): void {
    if (!this.game.soundsOn()) {
      return;
    }
    this.sound(cue);
    // Vibration is a nicety: a phone that can't do it is not an error.
    void this.vibrate(cue)?.catch(() => undefined);
  }

  private sound(cue: Cue): void {
    if (typeof AudioContext === 'undefined') {
      return;
    }
    this.audio ??= new AudioContext();
    void this.audio.resume().catch(() => undefined);
    const { wave, volume, notes } = SOUNDS[cue];
    const now = this.audio.currentTime;
    for (const [pitch, start, length] of notes) {
      const oscillator = this.audio.createOscillator();
      const gain = this.audio.createGain();
      oscillator.type = wave;
      oscillator.frequency.value = pitch;
      gain.gain.setValueAtTime(volume, now + start);
      gain.gain.exponentialRampToValueAtTime(0.001, now + start + length);
      oscillator.connect(gain).connect(this.audio.destination);
      oscillator.start(now + start);
      oscillator.stop(now + start + length);
    }
  }

  private vibrate(cue: Cue): Promise<void> | undefined {
    switch (cue) {
      case 'tap':
        return Haptics.impact({ style: ImpactStyle.Light });
      case 'correct':
      case 'celebrate':
        return Haptics.notification({ type: NotificationType.Success });
      case 'wrong':
        return Haptics.notification({ type: NotificationType.Warning });
      default:
        return undefined;
    }
  }
}
