import type { FormFieldSchema } from '../api/client'
import { FieldInput } from './FieldInput'

/** One question and the companion fields the seed emits beside it. */
export interface QuestionGroup {
  key: string
  index: number
  question: FormFieldSchema
  comments?: FormFieldSchema
  proof?: FormFieldSchema
}

interface QuestionCardProps {
  group: QuestionGroup
  answers: Record<string, unknown>
  errors: Record<string, string[]>
  onChange: (name: string, value: unknown) => void
}

/**
 * One question as its own component: the number, the question text, its marks and the answer on the
 * first row, then the comment box and the attachment/link slot beneath it. A question without a proof
 * field simply has no attachment column, so nothing is rendered that cannot be answered.
 */
export function QuestionCard({ group, answers, errors, onChange }: QuestionCardProps) {
  const { question, comments, proof } = group

  return (
    <article className="question" aria-labelledby={`${question.name}-label`}>
      <div className="question__row">
        <span className="question__index" aria-hidden="true">
          {group.index}
        </span>
        <p className="question__label" id={`${question.name}-label`}>
          {question.label}
          {question.required && (
            <span className="required" aria-hidden="true">
              {' '}
              *
            </span>
          )}
        </p>
        <span className="question__marks">{question.maxMarks ?? '—'}</span>
        <div className="question__answer">
          <FieldInput
            field={question}
            value={answers[question.name]}
            error={errors[question.name]}
            onChange={(value) => onChange(question.name, value)}
          />
        </div>
      </div>

      {(comments || proof) && (
        <div className="question__detail">
          {comments && (
            <div className="question__comments">
              <span className="question__detail-label">{comments.label}</span>
              <FieldInput
                field={comments}
                value={answers[comments.name]}
                error={errors[comments.name]}
                onChange={(value) => onChange(comments.name, value)}
              />
            </div>
          )}

          {proof && (
            <div className="question__attachment">
              <span className="question__detail-label">{proof.label}</span>
              <FieldInput
                field={proof}
                value={answers[proof.name]}
                error={errors[proof.name]}
                onChange={(value) => onChange(proof.name, value)}
              />
            </div>
          )}
        </div>
      )}
    </article>
  )
}
