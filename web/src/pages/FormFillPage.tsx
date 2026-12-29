import { useState } from 'react'
import { ApiError, getTemplate, submitForm, type FormFieldSchema, type FormSchema } from '../api/client'
import { QuestionCard, type QuestionGroup } from '../components/QuestionCard'
import { useAsync } from '../hooks/useAsync'
import { formatScore, scoreForm } from '../lib/scoring'
import { navigate } from '../router'

export function FormFillPage({ templateId }: { templateId: string }) {
  const template = useAsync(() => getTemplate(templateId), [templateId])
  const [answers, setAnswers] = useState<Record<string, unknown>>({})
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState('')
  const [submitting, setSubmitting] = useState(false)

  const setAnswer = (name: string, value: unknown) => {
    setAnswers((current) => ({ ...current, [name]: value }))
  }

  const onSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault()

    if (template.result.state !== 'ready') {
      return
    }

    setSubmitting(true)
    setErrors({})
    setFormError('')

    try {
      const submission = await submitForm(templateId, buildPayload(template.result.data.schema, answers))

      navigate(`/submissions/${submission.id}`)
    } catch (caught) {
      if (caught instanceof ApiError) {
        setErrors(caught.errors ?? {})
        setFormError(caught.message)
      } else {
        setFormError('The assessment could not be submitted.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  if (template.result.state === 'loading') {
    return <p className="muted">Loading form...</p>
  }

  if (template.result.state === 'error') {
    return (
      <section className="panel">
        <h1>Form unavailable</h1>
        <p className="error">{template.result.message}</p>
        <button type="button" className="button" onClick={() => navigate('/forms')}>
          Back to forms
        </button>
      </section>
    )
  }

  const detail = template.result.data
  const schema = detail.schema
  const score = scoreForm(schema, answers)
  const sectionScores = new Map(score.sections.map((section) => [section.id, section]))

  return (
    <form className="assessment" onSubmit={onSubmit} noValidate>
      <header className="form-head">
        <div>
          <p className="eyebrow">Assessment</p>
          <h1>{detail.title}</h1>
          <p className="muted">{detail.description || 'Complete every section, then submit.'}</p>
        </div>
        <div className="form-head__meta">
          {schema.dueDate && <span className="due">Due {schema.dueDate}</span>}
          <span className="badge">v{detail.version}</span>
        </div>
      </header>

      <ol className="stepper" aria-label="Progress">
        <li className="stepper__step is-done">
          <span className="stepper__dot">1</span>
          <span className="stepper__label">Details</span>
        </li>
        <li className="stepper__step is-active">
          <span className="stepper__dot">2</span>
          <span className="stepper__label">Assessment</span>
        </li>
        <li className="stepper__step">
          <span className="stepper__dot">3</span>
          <span className="stepper__label">Submit</span>
        </li>
      </ol>

      {schema.sections.map((section, sectionIndex) => (
        <section
          key={section.id}
          className={`section-card section-card--tone-${(sectionIndex % 5) + 1}`}
          aria-labelledby={`${section.id}-title`}
        >
          <div className="section-card__head">
            <span className="section-card__icon">{sectionIndex + 1}</span>
            <h2 className="section-card__title" id={`${section.id}-title`}>
              {section.title}
            </h2>
            {section.weightage !== undefined && (
              <span className="section-card__weight">{section.weightage}% weight</span>
            )}
            <span className="section-card__total">
              {formatScore(sectionScores.get(section.id)?.earned ?? 0)} /{' '}
              {sectionScores.get(section.id)?.max ?? 0} marks
            </span>
          </div>

          <div className="questions">
            {groupQuestions(section.fields).map((group) => (
              <QuestionCard
                key={group.key}
                group={group}
                answers={answers}
                errors={errors}
                onChange={setAnswer}
              />
            ))}
          </div>
        </section>
      ))}

      <div className="total-bar">
        <span>Weighted score</span>
        <strong>
          {formatScore(score.total)} of {formatScore(score.maxTotal)}
        </strong>
        <span className="total-bar__hint">
          Each section&apos;s marks are scaled by its weightage, so the total is out of 100.
        </span>
      </div>

      {formError && (
        <p className="error" role="alert">
          {formError}
        </p>
      )}

      <footer className="form-footer">
        <button type="button" className="button button--ghost" onClick={() => navigate('/forms')}>
          Cancel
        </button>
        <button type="submit" className="button" disabled={submitting}>
          {submitting ? 'Submitting...' : 'Submit assessment'}
        </button>
      </footer>
    </form>
  )
}

/**
 * Groups a section's fields into one entry per question. The seed emits `<name>Comments` and
 * `<name>Proof` beside `<name>`, so a companion attaches to the question it names and anything else
 * starts a new card.
 */
function groupQuestions(fields: FormFieldSchema[]): QuestionGroup[] {
  const groups: QuestionGroup[] = []
  const byName = new Map<string, QuestionGroup>()

  for (const field of fields) {
    const companion = companionOf(field.name, byName)

    if (companion) {
      if (companion.kind === 'comments') {
        companion.group.comments = field
      } else {
        companion.group.proof = field
      }

      continue
    }

    const group: QuestionGroup = { key: field.name, index: groups.length + 1, question: field }

    groups.push(group)
    byName.set(field.name, group)
  }

  return groups
}

function companionOf(
  name: string,
  byName: Map<string, QuestionGroup>,
): { group: QuestionGroup; kind: 'comments' | 'proof' } | null {
  const suffixes = [
    { suffix: 'Comments', kind: 'comments' },
    { suffix: 'Proof', kind: 'proof' },
  ] as const

  for (const { suffix, kind } of suffixes) {
    if (!name.endsWith(suffix)) {
      continue
    }

    const group = byName.get(name.slice(0, -suffix.length))

    if (group) {
      return { group, kind }
    }
  }

  return null
}

function buildPayload(schema: FormSchema, answers: Record<string, unknown>): Record<string, unknown> {
  const data: Record<string, unknown> = {}

  for (const section of schema.sections) {
    for (const field of section.fields) {
      const value = answers[field.name]

      if (value === undefined || value === null) {
        continue
      }

      if (typeof value === 'string' && value.trim() === '') {
        continue
      }

      if (field.type === 'number' || field.type === 'input-number') {
        const parsed = Number(value)

        if (!Number.isNaN(parsed)) {
          data[field.name] = parsed
        }

        continue
      }

      if (field.type === 'proof') {
        const proof = value as { kind?: string; url?: string; fileId?: string; fileName?: string }

        if (proof.kind === 'link' && proof.url?.trim()) {
          data[field.name] = { kind: 'link', url: proof.url.trim() }
        } else if (proof.kind === 'upload' && proof.fileId) {
          data[field.name] = { kind: 'upload', fileId: proof.fileId, fileName: proof.fileName }
        }

        continue
      }

      data[field.name] = value
    }
  }

  return data
}
