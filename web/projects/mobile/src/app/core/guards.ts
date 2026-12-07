import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { PlayerService } from './player.service';

/**
 * Lets the player into the app once they have picked topics (PRD FR-T1); otherwise sends them to onboarding.
 * The guest account is created silently on the first call (PRD FR-A1). If the API is unreachable the
 * navigation continues, and each screen shows its own retry state.
 */
export const interestsGuard: CanActivateFn = async () => {
  const router = inject(Router);
  try {
    const me = await inject(PlayerService).load();
    return me.interestTopicIds.length > 0 ? true : router.createUrlTree(['/onboarding']);
  } catch {
    return true;
  }
};
