import { getAppraisalStates, listAppraisals, listSubmissions, listTemplates, listUsers } from '../api/client'
import { useAuth } from '../auth/context'
import { useAsync } from '../hooks/useAsync'
import { formatDateTime } from '../lib/format'
import { formatScore } from '../lib/scoring'
import { navigate } from '../router'

export function DashboardPage() {
  const { state } = useAuth()
  const user = state.status === 'signed-in' ? state.user : null
  const templates = useAsync(listTemplates, [])
  const submissions = useAsync(listSubmissions, [])
  const states = useAsync(getAppraisalStates, [])
  const appraisals = useAsync(listAppraisals, [])

  const isOversight = ['Administrator', 'Hr', 'ViceChancellor', 'Dean', 'Reviewer'].some((role) =>
    user?.roles.includes(role),
  )
  const people = useAsync(() => (isOversight ? listUsers() : Promise.resolve([])), [isOversight])
  const directory = people.result.state === 'ready' ? people.result.data : []
  const allAppraisals = appraisals.result.state === 'ready' ? appraisals.result.data : []
  const countByStatus = (status: string) =>
    allAppraisals.filter((item) => item.status === status).length

  const myAppraisals = appraisals.result.state === 'ready' ? appraisals.result.data : []
  const awaitingDecision = myAppraisals.filter(
    (item) => item.status === 'HodAssessmentCompleted' && item.facultyUserId === user?.id,
  )

  const availableForms = templates.result.state === 'ready' ? templates.result.data.length : null
  const mySubmissions = submissions.result.state === 'ready' ? submissions.result.data : null
  const recent = mySubmissions
    ? [...mySubmissions].sort((a, b) => b.submittedAt.localeCompare(a.submittedAt)).slice(0, 5)
    : []

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Dashboard</p>
          <h1>Welcome back, {user?.displayName ?? 'colleague'}</h1>
          <p className="muted">
            {user?.email} · {user?.roles.join(', ')}
          </p>
        </div>
        <button type="button" className="button" onClick={() => navigate('/forms')}>
          Start an assessment
        </button>
      </header>

      <section className="stats" aria-label="Summary">
        <article className="stat">
          <span className="stat__label">Available forms</span>
          <strong className="stat__value">{availableForms ?? '—'}</strong>
          <span className="stat__hint">Published appraisal templates</span>
        </article>
        <article className="stat">
          <span className="stat__label">My submissions</span>
          <strong className="stat__value">{mySubmissions?.length ?? '—'}</strong>
          <span className="stat__hint">Assessments you have submitted</span>
        </article>
        <article className="stat">
          <span className="stat__label">Roles</span>
          <strong className="stat__value stat__value--text">{user?.roles.join(' · ') ?? '—'}</strong>
          <span className="stat__hint">Granted by the identity store</span>
        </article>
      </section>

      {awaitingDecision.length > 0 && (
        <section className="panel" aria-labelledby="decision-pending-heading">
          <div className="panel__head">
            <h2 id="decision-pending-heading">Your appraiser has scored you</h2>
            <button type="button" className="link" onClick={() => navigate('/appraisals')}>
              View all
            </button>
          </div>
          <p className="muted">
            Compare the marks with your self-appraisal, then agree or disagree.
          </p>
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Form</th>
                <th scope="col">Self (A)</th>
                <th scope="col">Appraiser (B)</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {awaitingDecision.map((item) => (
                <tr key={item.id}>
                  <td>{item.templateKey}</td>
                  <td>{formatScore(item.selfScore)}</td>
                  <td>{item.appraiserScore === null ? '—' : formatScore(item.appraiserScore)}</td>
                  <td className="table__actions">
                    <button
                      type="button"
                      className="link"
                      onClick={() => navigate(`/appraisals/${item.id}`)}
                    >
                      Agree or disagree
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}

      {isOversight && (
        <section className="panel" aria-labelledby="oversight-heading">
          <div className="panel__head">
            <h2 id="oversight-heading">Progress across the institution</h2>
            <button type="button" className="link" onClick={() => navigate('/submissions')}>
              Submission statistics
            </button>
          </div>
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Stage</th>
                <th scope="col">Appraisals</th>
              </tr>
            </thead>
            <tbody>
              <tr>
                <th scope="row">People in the directory</th>
                <td>{directory.length}</td>
              </tr>
              <tr>
                <th scope="row">Self appraisal pending (appraiser)</th>
                <td>{countByStatus('SubmittedToHod')}</td>
              </tr>
              <tr>
                <th scope="row">Appraiser completed (faculty decision)</th>
                <td>{countByStatus('HodAssessmentCompleted')}</td>
              </tr>
              <tr>
                <th scope="row">Satisfied</th>
                <td>{countByStatus('AcceptedByFaculty')}</td>
              </tr>
              <tr>
                <th scope="row">Not satisfied (reviewer pending)</th>
                <td>{countByStatus('RejectedByFaculty')}</td>
              </tr>
              <tr>
                <th scope="row">Reviewer completed</th>
                <td>{countByStatus('ForwardedToHr')}</td>
              </tr>
            </tbody>
          </table>
        </section>
      )}

      <section className="panel" aria-labelledby="recent-heading">
        <div className="panel__head">
          <h2 id="recent-heading">Recent submissions</h2>
          <button type="button" className="link" onClick={() => navigate('/submissions')}>
            View all
          </button>
        </div>

        {submissions.result.state === 'loading' && <p className="muted">Loading submissions...</p>}
        {submissions.result.state === 'error' && (
          <p className="error">Could not load submissions — {submissions.result.message}</p>
        )}
        {submissions.result.state === 'ready' && recent.length === 0 && (
          <p className="muted">Nothing submitted yet. Pick a form to begin.</p>
        )}
        {recent.length > 0 && (
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Form</th>
                <th scope="col">Version</th>
                <th scope="col">Submitted</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {recent.map((submission) => (
                <tr key={submission.id}>
                  <td>{submission.templateKey}</td>
                  <td>v{submission.templateVersion}</td>
                  <td>{formatDateTime(submission.submittedAt)}</td>
                  <td className="table__actions">
                    <button
                      type="button"
                      className="link"
                      onClick={() => navigate(`/submissions/${submission.id}`)}
                    >
                      Open
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="panel" aria-labelledby="workflow-heading">
        <div className="panel__head">
          <h2 id="workflow-heading">Appraisal workflow</h2>
          <span className="muted">Served by the API so the UI never duplicates the state machine.</span>
        </div>

        {states.result.state === 'loading' && <p className="muted">Loading states...</p>}
        {states.result.state === 'error' && (
          <p className="error">Could not load states — {states.result.message}</p>
        )}
        {states.result.state === 'ready' && (
          <table className="table">
            <thead>
              <tr>
                <th scope="col">State</th>
                <th scope="col">Allowed next</th>
              </tr>
            </thead>
            <tbody>
              {states.result.data.map((item) => (
                <tr key={item.status}>
                  <th scope="row">
                    {item.status}
                    {item.isTerminal && <span className="tag">terminal</span>}
                  </th>
                  <td>{item.nextStates.length > 0 ? item.nextStates.join(' · ') : <span className="muted">—</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </>
  )
}
