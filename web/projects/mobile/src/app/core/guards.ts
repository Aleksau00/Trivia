import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { GameService } from '../game/game.service';

/**
 * Lets the player into the app once they have picked topics (PRD FR-T1); otherwise sends them to onboarding.
 * If loading fails, navigation continues and each screen shows its own retry state.
 */
export const interestsGuard: CanActivateFn = async () => {
  const router = inject(Router);
  const game = inject(GameService);
  try {
    await game.ready();
  } catch {
    return true;
  }
  return game.interests().length > 0 ? true : router.createUrlTree(['/onboarding']);
};
