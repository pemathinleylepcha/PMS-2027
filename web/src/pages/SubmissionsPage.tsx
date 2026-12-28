import { listSubmissions } from '../api/client'
import { useAsync } from '../hooks/useAsync'
import { formatDateTime } from '../lib/format'
import { navigate } from '../router'

export function SubmissionsPage() {
  const submissions = useAsync(listSubmissions, [])

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Submissions</p>
          <h1>My submissions</h1>
          <p className="muted">Every assessment you have submitted, newest first.</p>
        </div>
      </header>

      {submissions.result.state === 'loading' && <p className="muted">Loading submissions...</p>}
      {submissions.result.state === 'error' && (
        <p className="error">Could not load submissions — {submissions.result.message}</p>
      )}

      {submissions.result.state === 'ready' && submissions.result.data.length === 0 && (
        <section className="panel">
          <p className="muted">Nothing submitted yet.</p>
          <button type="button" className="button" onClick={() => navigate('/forms')}>
            Choose a form
          </button>
        </section>
      )}

      {submissions.result.state === 'ready' && submissions.result.data.length > 0 && (
        <section className="panel">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Form</th>
                <th scope="col">Submitted by</th>
                <th scope="col">Version</th>
                <th scope="col">Submitted</th>
                <th scope="col">Answers</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {[...submissions.result.data]
                .sort((a, b) => b.submittedAt.localeCompare(a.submittedAt))
                .map((submission) => (
                  <tr key={submission.id}>
                    <td>{submission.templateKey}</td>
                    <td>{submission.submittedByEmail}</td>
                    <td>v{submission.templateVersion}</td>
                    <td>{formatDateTime(submission.submittedAt)}</td>
                    <td>{Object.keys(submission.data).length}</td>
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
        </section>
      )}
    </>
  )
}
