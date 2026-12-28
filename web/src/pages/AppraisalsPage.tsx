import { listAppraisals, type AppraisalSummary } from '../api/client'
import { useAuth } from '../auth/context'
import { useAsync } from '../hooks/useAsync'
import { formatDateTime } from '../lib/format'
import { formatScore } from '../lib/scoring'
import { navigate } from '../router'

/// The states that need the signed-in person to act, and what they have to do.
const actionFor = (appraisal: AppraisalSummary, userId: string | undefined): string | null => {
  if (!userId) {
    return null
  }

  if (appraisal.status === 'HodAssessmentCompleted' && appraisal.facultyUserId === userId) {
    return 'Agree or disagree'
  }

  if (appraisal.status === 'SubmittedToHod' && appraisal.appraiserUserId === userId) {
    return 'Score it'
  }

  if (appraisal.status === 'RejectedByFaculty' && appraisal.facultyUserId !== userId) {
    return 'Review it'
  }

  return null
}

export function AppraisalsPage() {
  const { state } = useAuth()
  const user = state.status === 'signed-in' ? state.user : null
  const appraisals = useAsync(listAppraisals, [])

  const rows = appraisals.result.state === 'ready' ? appraisals.result.data : []
  const waiting = rows.filter((row) => actionFor(row, user?.id) !== null)
  const disagreements = rows.filter((row) => row.status === 'RejectedByFaculty')
  const ordered = [...rows].sort((a, b) => {
    const rank = (status: string) => (status === 'RejectedByFaculty' ? 0 : 1)
    return rank(a.status) - rank(b.status)
  })

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Appraisals</p>
          <h1>My appraisals</h1>
          <p className="muted">
            Your own appraisal and the ones you appraise. Open one to compare the self-appraisal with the
            appraiser&apos;s marks.
          </p>
        </div>
        <button type="button" className="button button--ghost" onClick={() => navigate('/forms')}>
          Open my form
        </button>
      </header>

      {appraisals.result.state === 'loading' && <p className="muted">Loading appraisals...</p>}
      {appraisals.result.state === 'error' && (
        <p className="error">Could not load appraisals — {appraisals.result.message}</p>
      )}

      {appraisals.result.state === 'ready' && rows.length === 0 && (
        <section className="panel">
          <p className="muted">
            No appraisal yet. Submit your assigned form and it appears here for your appraiser.
          </p>
        </section>
      )}

      {waiting.length > 0 && (
        <p className="notice" role="status">
          {waiting.length} appraisal{waiting.length === 1 ? '' : 's'} waiting for you.
        </p>
      )}

      {disagreements.length > 0 && (
        <p className="notice notice--danger" role="status">
          {disagreements.length} disagreement{disagreements.length === 1 ? '' : 's'} waiting for the
          reviewer, listed first.
        </p>
      )}

      {rows.length > 0 && (
        <section className="panel">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Form</th>
                <th scope="col">Faculty</th>
                <th scope="col">Status</th>
                <th scope="col">Self (A)</th>
                <th scope="col">Appraiser (B)</th>
                <th scope="col">Started</th>
                <th scope="col">Action</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {ordered.map((appraisal) => {
                const action = actionFor(appraisal, user?.id)

                return (
                  <tr key={appraisal.id}>
                    <td>
                      {appraisal.templateKey}
                      <span className="muted"> v{appraisal.templateVersion}</span>
                    </td>
                    <td>{appraisal.facultyEmail}</td>
                    <td>
                      <span className={action ? 'badge badge--warn' : 'badge'}>{appraisal.status}</span>
                    </td>
                    <td>{formatScore(appraisal.selfScore)}</td>
                    <td>{appraisal.appraiserScore === null ? '—' : formatScore(appraisal.appraiserScore)}</td>
                    <td>{formatDateTime(appraisal.createdAt)}</td>
                    <td>{action ?? <span className="muted">—</span>}</td>
                    <td className="table__actions">
                      <button
                        type="button"
                        className="link"
                        onClick={() => navigate(`/appraisals/${appraisal.id}`)}
                      >
                        Open
                      </button>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </section>
      )}
    </>
  )
}
