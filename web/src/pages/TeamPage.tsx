import { getTeamAppraisals } from '../api/client'
import { useAsync } from '../hooks/useAsync'
import { navigate } from '../router'

export function TeamPage() {
  const team = useAsync(getTeamAppraisals, [])

  const rows = team.result.state === 'ready' ? team.result.data : []
  const submitted = rows.filter((row) => row.hasSubmitted).length
  const outstanding = rows.length - submitted

  return (
    <>
      <header className="page__head">
        <div>
          <h1>My team</h1>
          <p className="muted">
            Everyone below you, and whether their self-appraisal has arrived. Open a row to score it.
          </p>
        </div>
      </header>

      {team.result.state === 'loading' && <p className="muted">Loading your team...</p>}

      {team.result.state === 'error' && (
        <p className="notice notice--danger" role="alert">
          {team.result.message}
        </p>
      )}

      {team.result.state === 'ready' && (
        <>
          <section className="stats" aria-label="Team summary">
            <div className="stat">
              <span className="stat__value">{rows.length}</span>
              <span className="stat__label">In your team</span>
            </div>
            <div className="stat">
              <span className="stat__value">{submitted}</span>
              <span className="stat__label">Submitted</span>
            </div>
            <div className="stat">
              <span className="stat__value">{outstanding}</span>
              <span className="stat__label">Outstanding</span>
            </div>
          </section>

          {rows.length === 0 && (
            <p className="notice">Nobody reports to you, so there is nothing to appraise.</p>
          )}

          {rows.length > 0 && (
            <section className="panel" aria-labelledby="team-heading">
              <h2 id="team-heading">Submissions</h2>
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">Person</th>
                    <th scope="col">Department</th>
                    <th scope="col">Self (A)</th>
                    <th scope="col">Appraiser (B)</th>
                    <th scope="col">Status</th>
                    <th scope="col">Decision</th>
                    <th scope="col">Action</th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map((row) => (
                    <tr key={row.userId}>
                      <td>
                        <span className="person">
                          <span className="avatar" aria-hidden="true">
                            {row.initials}
                          </span>
                          <span>
                            <strong>{row.fullName}</strong>
                            <small className="muted">{row.email}</small>
                          </span>
                        </span>
                      </td>
                      <td>{row.department}</td>
                      <td>{row.selfScore === null ? '—' : row.selfScore.toFixed(2)}</td>
                      <td>{row.appraiserScore === null ? '—' : row.appraiserScore.toFixed(2)}</td>
                      <td>
                        {row.hasSubmitted ? (
                          <span className="tag tag--ok">{row.status}</span>
                        ) : (
                          <span className="tag">Not submitted</span>
                        )}
                      </td>
                      <td>{row.decision ?? '—'}</td>
                      <td>
                        {row.appraisalId ? (
                          <button
                            type="button"
                            className="button button--ghost"
                            onClick={() => navigate(`/appraisals/${row.appraisalId}`)}
                          >
                            Open
                          </button>
                        ) : (
                          <span className="muted">Waiting</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          )}
        </>
      )}
    </>
  )
}
