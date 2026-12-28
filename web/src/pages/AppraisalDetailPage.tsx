import { useState } from 'react'
import {
  getAppraisal,
  getTemplate,
  recordDecision,
  recordReviewerDecision,
  submitAppraiserAssessment,
  type AppraisalDetail,
  type FormFieldSchema,
  type FormSchema,
} from '../api/client'
import { useAuth } from '../auth/context'
import { ProofValue } from '../components/ProofValue'
import { useAsync } from '../hooks/useAsync'
import { formatDateTime } from '../lib/format'
import { formatScore, scoreForm } from '../lib/scoring'
import { navigate } from '../router'

export function AppraisalDetailPage({ appraisalId }: { appraisalId: string }) {
  const appraisal = useAsync(() => getAppraisal(appraisalId), [appraisalId])

  if (appraisal.result.state === 'loading') {
    return <p className="muted">Loading appraisal...</p>
  }

  if (appraisal.result.state === 'error') {
    return (
      <section className="panel">
        <h1>Appraisal unavailable</h1>
        <p className="error">{appraisal.result.message}</p>
        <button type="button" className="button" onClick={() => navigate('/team')}>
          Back to my team
        </button>
      </section>
    )
  }

  return <AppraisalBody appraisal={appraisal.result.data} onChanged={appraisal.reload} />
}

function AppraisalBody({ appraisal, onChanged }: { appraisal: AppraisalDetail; onChanged: () => void }) {
  const { state } = useAuth()
  const template = useAsync(() => getTemplate(appraisal.templateId), [appraisal.templateId])
  const user = state.status === 'signed-in' ? state.user : null

  const isAppraiser = user?.id === appraisal.appraiserUserId
  const isFaculty = user?.id === appraisal.facultyUserId
  const isReviewer = user?.id === appraisal.reviewerUserId
  const canScore = isAppraiser && appraisal.status === 'SubmittedToHod'

  const schema = template.result.state === 'ready' ? template.result.data.schema : null
  const selfScore = schema ? scoreForm(schema, appraisal.selfData) : null
  const appraiserScore = schema && appraisal.appraiserData ? scoreForm(schema, appraisal.appraiserData) : null

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Appraisal</p>
          <h1>{template.result.state === 'ready' ? template.result.data.title : appraisal.templateKey}</h1>
          <p className="muted">
            {appraisal.facultyEmail} · v{appraisal.templateVersion} · started{' '}
            {formatDateTime(appraisal.createdAt)}
          </p>
        </div>
        <button type="button" className="button button--ghost" onClick={() => navigate('/team')}>
          Back
        </button>
      </header>

      <section className="stats" aria-label="Appraisal summary">
        <div className="stat">
          <span className="stat__value">{appraisal.status}</span>
          <span className="stat__label">Status</span>
        </div>
        <div className="stat">
          <span className="stat__value">{formatScore(appraisal.selfScore)}</span>
          <span className="stat__label">Self score (A)</span>
        </div>
        <div className="stat">
          <span className="stat__value">
            {appraisal.appraiserScore === null ? '—' : formatScore(appraisal.appraiserScore)}
          </span>
          <span className="stat__label">Appraiser score (B)</span>
        </div>
        <div className="stat">
          <span className="stat__value">{appraisal.decision ?? '—'}</span>
          <span className="stat__label">Faculty decision</span>
        </div>
      </section>

      {appraisal.decisionComment && (
        <p className="notice">
          <strong>{appraisal.decision}</strong> — {appraisal.decisionComment}
        </p>
      )}

      {isFaculty && appraisal.status === 'HodAssessmentCompleted' && (
        <FacultyDecision appraisal={appraisal} onDone={onChanged} />
      )}

      {isReviewer && appraisal.status === 'RejectedByFaculty' && schema && (
        <ReviewerDecision appraisal={appraisal} schema={schema} onDone={onChanged} />
      )}

      {appraisal.status === 'ForwardedToHr' && (
        <section className="panel" aria-labelledby="reviewed-heading">
          <h2 id="reviewed-heading">Reviewer decision</h2>
          <p className="muted">
            Reviewed score {formatScore(appraisal.reviewedScore ?? appraisal.appraiserScore ?? 0)} after
            adjustments.
          </p>
          {appraisal.reviewerComment && (
            <p className="notice">
              <strong>Reviewer note</strong> — {appraisal.reviewerComment}
            </p>
          )}
        </section>
      )}

      {schema ? (
        <AppraisalTable
          appraisal={appraisal}
          schema={schema}
          canScore={canScore}
          selfScore={selfScore}
          appraiserScore={appraiserScore}
          onDone={onChanged}
        />
      ) : (
        <p className="muted">Loading the form...</p>
      )}
    </>
  )
}

function AppraisalTable({
  appraisal,
  schema,
  canScore,
  selfScore,
  appraiserScore,
  onDone,
}: {
  appraisal: AppraisalDetail
  schema: FormSchema
  canScore: boolean
  selfScore: ReturnType<typeof scoreForm> | null
  appraiserScore: ReturnType<typeof scoreForm> | null
  onDone: () => void
}) {
  const [values, setValues] = useState<Record<string, string>>({})
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const onSubmit = async (event: React.FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)

    const data: Record<string, unknown> = {}

    for (const section of schema.sections) {
      for (const field of section.fields) {
        if (field.type === 'proof') {
          continue
        }

        const raw = values[field.name]

        if (raw === undefined || raw.trim() === '') {
          continue
        }

        data[field.name] = field.type === 'number' ? Number(raw) : raw
      }
    }

    try {
      await submitAppraiserAssessment(appraisal.id, data)
      onDone()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not save the assessment.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <form onSubmit={onSubmit}>
      {canScore && (
        <p className="notice">
          Score each question in the Appraiser column beside the self-appraisal, then submit once at the
          end.
        </p>
      )}

      {error && (
        <p className="notice notice--danger" role="alert">
          {error}
        </p>
      )}

      {schema.sections.map((section, index) => (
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
            {selfScore && (
              <span className="section-card__total">
                A {formatScore(selfScore.sections.find((s) => s.id === section.id)?.weighted ?? 0)}
                {appraiserScore && (
                  <>
                    {' · '}B{' '}
                    {formatScore(appraiserScore.sections.find((s) => s.id === section.id)?.weighted ?? 0)}
                  </>
                )}
              </span>
            )}
          </div>

          <table className="questions">
            <thead>
              <tr>
                <th scope="col">#</th>
                <th scope="col">Question</th>
                <th scope="col">Marks</th>
                <th scope="col">Self appraisal (A)</th>
                <th scope="col">Appraiser (B)</th>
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
                  <td className="questions__answer">
                    <ProofValue value={appraisal.selfData[field.name]} />
                  </td>
                  <td className="questions__answer">
                    {canScore ? (
                      <AppraiserInput
                        field={field}
                        value={values[field.name] ?? ''}
                        onChange={(next) =>
                          setValues((current) => ({ ...current, [field.name]: next }))
                        }
                      />
                    ) : appraisal.appraiserData ? (
                      <ProofValue value={appraisal.appraiserData[field.name]} />
                    ) : (
                      <span className="muted">Not scored yet</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ))}

      {canScore && (
        <div className="actions">
          <button type="submit" className="button" disabled={busy}>
            {busy ? 'Saving...' : 'Submit assessment'}
          </button>
        </div>
      )}
    </form>
  )
}

function AppraiserInput({
  field,
  value,
  onChange,
}: {
  field: FormFieldSchema
  value: string
  onChange: (next: string) => void
}) {
  if (field.type === 'number') {
    return (
      <input
        className="input input--inline"
        type="number"
        step="any"
        min={0}
        max={field.maxMarks}
        aria-label={`Appraiser marks for ${field.label}`}
        value={value}
        onChange={(event) => onChange(event.target.value)}
      />
    )
  }

  if (field.type === 'proof') {
    return (
      <span className="muted" title="Only the person being appraised supplies evidence">
        —
      </span>
    )
  }

  if (field.type === 'textarea') {
    return (
      <textarea
        className="input input--inline"
        rows={2}
        aria-label={`Appraiser remark for ${field.label}`}
        value={value}
        onChange={(event) => onChange(event.target.value)}
      />
    )
  }

  return (
    <input
      className="input input--inline"
      type="text"
      aria-label={`Appraiser answer for ${field.label}`}
      value={value}
      onChange={(event) => onChange(event.target.value)}
    />
  )
}

function FacultyDecision({ appraisal, onDone }: { appraisal: AppraisalDetail; onDone: () => void }) {
  const [comment, setComment] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const send = async (decision: 'Agree' | 'Disagree') => {
    setBusy(true)
    setError(null)

    try {
      await recordDecision(appraisal.id, decision, comment)
      onDone()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not record your decision.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="panel" aria-labelledby="decision-heading">
      <h2 id="decision-heading">Do you agree with the appraiser&apos;s marks?</h2>
      <p className="muted">
        Your appraiser scored {formatScore(appraisal.appraiserScore ?? 0)}. Agreeing closes the appraisal;
        disagreeing sends it to the reviewer.
      </p>

      {error && (
        <p className="notice notice--danger" role="alert">
          {error}
        </p>
      )}

      <label className="field">
        <span className="field__label">Reason (required to disagree)</span>
        <textarea
          className="input"
          rows={3}
          value={comment}
          onChange={(event) => setComment(event.target.value)}
        />
      </label>

      <div className="actions">
        <button type="button" className="button" disabled={busy} onClick={() => void send('Agree')}>
          Agree
        </button>
        <button
          type="button"
          className="button button--ghost"
          disabled={busy || comment.trim().length === 0}
          onClick={() => void send('Disagree')}
        >
          Disagree
        </button>
      </div>
    </section>
  )
}

function ReviewerDecision({
  appraisal,
  schema,
  onDone,
}: {
  appraisal: AppraisalDetail
  schema: FormSchema
  onDone: () => void
}) {
  const [comment, setComment] = useState('')
  const [adjustments, setAdjustments] = useState<Record<string, string>>({})
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const send = async () => {
    setBusy(true)
    setError(null)

    const parsed: Record<string, number> = {}

    for (const [sectionId, raw] of Object.entries(adjustments)) {
      const value = Number(raw)

      if (raw.trim() !== '' && Number.isFinite(value) && value !== 0) {
        parsed[sectionId] = value
      }
    }

    try {
      await recordReviewerDecision(appraisal.id, comment, parsed)
      onDone()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not record the review.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="panel" aria-labelledby="review-heading">
      <h2 id="review-heading">Review the disagreement</h2>
      <p className="muted">
        {appraisal.facultyEmail} disagreed with the appraiser&apos;s marks. Adjust any section by a
        positive or negative amount, then forward to HR.
      </p>

      {error && (
        <p className="notice notice--danger" role="alert">
          {error}
        </p>
      )}

      <table className="table">
        <thead>
          <tr>
            <th scope="col">Section</th>
            <th scope="col">Adjustment</th>
          </tr>
        </thead>
        <tbody>
          {schema.sections.map((section) => (
            <tr key={section.id}>
              <th scope="row">{section.title}</th>
              <td>
                <input
                  className="input input--inline"
                  type="number"
                  step="any"
                  aria-label={`Adjustment for ${section.title}`}
                  value={adjustments[section.id] ?? ''}
                  onChange={(event) =>
                    setAdjustments((current) => ({ ...current, [section.id]: event.target.value }))
                  }
                />
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <label className="field">
        <span className="field__label">Review note</span>
        <textarea
          className="input"
          rows={3}
          value={comment}
          onChange={(event) => setComment(event.target.value)}
        />
      </label>

      <button type="button" className="button" disabled={busy} onClick={() => void send()}>
        {busy ? 'Saving...' : 'Forward to HR'}
      </button>
    </section>
  )
}
