import { FormArray, FormControl, FormGroup, Validators } from '@angular/forms';
import { AdminQuestionDto, Difficulty, QuestionType, SaveQuestionRequest } from '@daily-trivia/shared';

/** Limits mirrored from the server's content rules (PRD §11.1); the server re-checks everything. */
export const MAX_PROMPT = 300;
export const MAX_EXPLANATION = 280;
export const MAX_OPTION = 200;

export type QuestionForm = FormGroup<{
  topicId: FormControl<number | null>;
  type: FormControl<QuestionType>;
  difficulty: FormControl<Difficulty>;
  prompt: FormControl<string>;
  explanation: FormControl<string>;
  sourceUrl: FormControl<string>;
  options: FormArray<FormControl<string>>;
  correctIndex: FormControl<number>;
}>;

export function questionForm(question?: AdminQuestionDto): QuestionForm {
  const type = question?.type ?? 'multipleChoice';
  return new FormGroup({
    // Null means no topic yet: allowed for drafts, required for approval (ADR 0003).
    topicId: new FormControl<number | null>(question ? question.topicId : null),
    type: new FormControl<QuestionType>(type, { nonNullable: true }),
    difficulty: new FormControl<Difficulty>(question?.difficulty ?? 'easy', { nonNullable: true }),
    prompt: new FormControl(question?.prompt ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(MAX_PROMPT)],
    }),
    explanation: new FormControl(question?.explanation ?? '', {
      nonNullable: true,
      validators: [Validators.maxLength(MAX_EXPLANATION)],
    }),
    sourceUrl: new FormControl(question?.sourceUrl ?? '', { nonNullable: true }),
    options: new FormArray(
      (question?.options.map((o) => o.text) ?? defaultOptions(type)).map(optionControl),
    ),
    correctIndex: new FormControl(Math.max(0, question?.options.findIndex((o) => o.isCorrect) ?? 0), {
      nonNullable: true,
    }),
  });
}

/** Switching type resets the options to that type's shape: 4 blanks, or True and False. */
export function resetOptions(form: QuestionForm, type: QuestionType): void {
  form.controls.options.clear();
  defaultOptions(type).forEach((text) => form.controls.options.push(optionControl(text)));
  form.controls.correctIndex.setValue(0);
}

export function toRequest(form: QuestionForm): SaveQuestionRequest {
  const value = form.getRawValue();
  return {
    topicId: value.topicId,
    type: value.type,
    difficulty: value.difficulty,
    prompt: value.prompt,
    explanation: value.explanation,
    sourceUrl: value.sourceUrl.trim() || null,
    options: value.options.map((text, i) => ({ text, isCorrect: i === value.correctIndex })),
  };
}

function defaultOptions(type: QuestionType): string[] {
  return type === 'trueFalse' ? ['True', 'False'] : ['', '', '', ''];
}

function optionControl(text: string): FormControl<string> {
  return new FormControl(text, { nonNullable: true, validators: [Validators.required, Validators.maxLength(MAX_OPTION)] });
}
