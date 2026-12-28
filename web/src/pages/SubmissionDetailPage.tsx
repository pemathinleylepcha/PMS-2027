import { getSubmission, getTemplate, type FormSubmission } from '../api/client'
import { useAsync } from '../hooks/useAsync'
import { formatDateTime } from '../lib/format'
import { formatScore, scoreForm } from '../lib/scoring'
import { navigate } from '../router'

export function SubmissionDetailPage({ submissionId }: { submissionId: string }) {
  const submission = useAsync(() => getSubmission(submissionId), [submissionId])

  if (submission.result.state === 'loading') {
    return <p className="muted">Loading submission...</p>
  }

  if (submission.result.state === 'error') {
    return (
      <section className="panel">
        <h1>Submission unavailable</h1>
        <p className="error">{submission.result.message}</p>
        <button type="button" className="button" onClick={() => navigate('/submissions')}>
          Back to submissions
        </button>
      </section>
    )
  }

  return <SubmissionBody submission={submission.result.data} />
}

function SubmissionBody({ submission }: { submission: FormSubmission }) {
  const template = useAsync(() => getTemplate(submission.templateId), [submission.templateId])

  const score =
    template.result.state === 'ready'
      ? scoreForm(template.result.data.schema, submission.data)
      : null

  const sectionScores = new Map((score?.sections ?? []).map((section) => [section.id, section]))

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Submission</p>
          <h1>{template.result.state === 'ready' ? template.result.data.title : submission.templateKey}</h1>
          <p className="muted">
            v{submission.templateVersion} · submitted {formatDateTime(submission.submittedAt)} by{' '}
            {submission.submittedByEmail}
          </p>
        </div>
        <button type="button" className="button button--ghost" onClick={() => navigate('/submissions')}>
          Back
        </button>
      </header>

      {score && (
        <div className="total-bar">
          <span>Weighted score</span>
          <strong>
            {formatScore(score.total)} of {formatScore(score.maxTotal)}
          </strong>
          <span className="total-bar__hint">
            Each section&apos;s marks are scaled by its weightage, so the total is out of 100.
          </span>
        </div>
      )}

      {template.result.state === 'ready' ? (
        template.result.data.schema.sections.map((section, index) => (
          <section
            key={section.id}
            className={`section-card section-card--tone-${(index % 5) + 1}`}
            aria-labelledby={`${section.id}-title`}
          >
            <div className="section-card__head">
              <span className="section-card__icon">{index + 1}</span>
              <h2 className="section-card__title" id={`${section.id}-title`}>
                {section.title}
              </h2>
              {section.weightage !== undefined && (
                <span className="section-card__weight">{section.weightage}% weight</span>
              )}
              {sectionScores.has(section.id) && (
                <span className="section-card__total">
                  {formatScore(sectionScores.get(section.id)?.earned ?? 0)} /{' '}
                  {sectionScores.get(section.id)?.max ?? 0} marks ·{' '}
                  {formatScore(sectionScores.get(section.id)?.weighted ?? 0)} weighted
                </span>
              )}
            </div>

            <table className="questions">
              <thead>
                <tr>
                  <th scope="col">#</th>
                  <th scope="col">Question</th>
                  <th scope="col">Marks</th>
                  <th scope="col">Answer</th>
                </tr>
              </thead>
              <tbody>
                {section.fields.map((field, fieldIndex) => (
                  <tr key={field.name}>
                    <td className="questions__index">{fieldIndex + 1}</td>
                    <th scope="row" className="questions__label">
                      {field.label}
                    </th>
                    <td className="questions__marks">{field.maxMarks ?? '—'}</td>
                    <td className="questions__answer">{formatValue(submission.data[field.name])}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        ))
      ) : (
        <section className="panel">
          <h2>Answers</h2>
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Field</th>
                <th scope="col">Answer</th>
              </tr>
            </thead>
            <tbody>
              {Object.entries(submission.data).map(([name, value]) => (
                <tr key={name}>
                  <th scope="row">{name}</th>
                  <td>{formatValue(value)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}
    </>
  )
}

function formatValue(value: unknown): string {
  if (value === null || value === undefined) {
    return '—'
  }

  if (typeof value === 'boolean') {
    return value ? 'Yes' : 'No'
  }

  if (typeof value === 'object') {
    const record = value as Record<string, unknown>

    if (record.kind === 'link') {
      return typeof record.url === 'string' ? record.url : '—'
    }

    if (record.kind === 'upload') {
      return typeof record.fileName === 'string' ? record.fileName : 'Uploaded file'
    }

    return JSON.stringify(value)
  }

  return String(value)
}
