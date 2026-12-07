import { Component, computed, inject, input } from '@angular/core';
import { AiReviewDto, Difficulty } from '@daily-trivia/shared';
import { label, Topics } from '../core/content';

const VERDICTS = {
  agrees: '✓ Answer checks out',
  disagrees: '✗ Claude doubts the marked answer',
  unsure: '? Claude could not confirm the answer',
} as const;

/** Claude's enrichment notes (PRD §11.4 step 2), shown next to the question while reviewing it. */
@Component({
  selector: 'adm-ai-review',
  template: `
    @let r = review();
    <section class="ai stack" aria-label="Claude's check">
      <p class="verdict">
        <span class="badge" [class.ok]="r.verdict === 'agrees'" [class.warn]="r.verdict !== 'agrees'">{{ verdict() }}</span>
        {{ r.verdictReason }}
      </p>
      @if (r.explanationDrafted) {
        <p class="note">Claude drafted the explanation. Check its facts before approving.</p>
      }
      @if (r.estimatedDifficulty !== difficulty()) {
        <p>
          Difficulty estimate: <strong>{{ label(r.estimatedDifficulty) }}</strong> (set as {{ label(difficulty()) }})
        </p>
      }
      @if (r.topicAssigned) {
        <p class="note">
          Claude placed this question in <strong>{{ topics.name(topicId()) }}</strong>. Check it fits.
        </p>
      }
      @if (r.suggestedTopicId !== null) {
        <p>Might fit better in <strong>{{ topics.name(r.suggestedTopicId) }}</strong></p>
      }
      @if (r.issues.length > 0) {
        <p>
          Issues:
          @for (issue of r.issues; track issue) {
            <span class="badge warn">{{ label(issue) }}</span>
          }
        </p>
      }
      @if (r.weakDistractors.length > 0) {
        <div>
          Weak wrong options:
          <ul>
            @for (d of r.weakDistractors; track d.option) {
              <li>
                <strong>{{ d.option }}</strong> → try <strong>{{ d.replacement }}</strong>
                <span class="hint">{{ d.reason }}</span>
              </li>
            }
          </ul>
        </div>
      }
    </section>
  `,
  styles: `
    .ai {
      gap: 8px;
      padding: 12px 16px;
      border: 1px dashed #c9ccd6;
      border-radius: 8px;
      background: #fafafe;
    }
    p,
    ul {
      margin: 0;
    }
    .verdict .badge {
      margin-left: 0;
      margin-right: 6px;
    }
  `,
})
export class AiReviewPanel {
  protected readonly topics = inject(Topics);
  protected readonly label = label;

  readonly review = input.required<AiReviewDto>();
  /** The difficulty the question is set to, to compare with Claude's estimate. */
  readonly difficulty = input.required<Difficulty>();
  /** The question's current topic, to name the one Claude assigned. */
  readonly topicId = input<number | null>(null);

  protected readonly verdict = computed(() => VERDICTS[this.review().verdict]);
}
