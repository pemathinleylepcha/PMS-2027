import { listSubmissions, listUsers } from '../api/client'
import { useAuth } from '../auth/context'
import { useAsync } from '../hooks/useAsync'
import { formatDateTime } from '../lib/format'
import { navigate } from '../router'

const oversightRoles = ['Administrator', 'Hr', 'ViceChancellor', 'Dean', 'Reviewer']

export function SubmissionsPage() {
  const { state } = useAuth()
  const user = state.status === 'signed-in' ? state.user : null
  const isOversight = oversightRoles.some((role) => user?.roles.includes(role))

  const submissions = useAsync(listSubmissions, [])
  const people = useAsync(() => (isOversight ? listUsers() : Promise.resolve([])), [isOversight])

  const rows = submissions.result.state === 'ready' ? submissions.result.data : []
  const directory = people.result.state === 'ready' ? people.result.data : []
  const departmentOf = (email: string) =>
    directory.find((person) => person.email === email)?.department ?? 'Unassigned'

  const byForm = new Map<string, number>()
  const byDepartment = new Map<string, number>()

  for (const submission of rows) {
    byForm.set(submission.templateKey, (byForm.get(submission.templateKey) ?? 0) + 1)
    const department = departmentOf(submission.submittedByEmail)
    byDepartment.set(department, (byDepartment.get(department) ?? 0) + 1)
  }

  const formStats = [...byForm.entries()].sort((a, b) => b[1] - a[1])
  const departmentStats = [...byDepartment.entries()].sort((a, b) => b[1] - a[1])
  const widest = Math.max(1, ...departmentStats.map(([, count]) => count))

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Submissions</p>
          <h1>{isOversight ? 'Submission statistics' : 'My submissions'}</h1>
          <p className="muted">
            {isOversight
              ? 'Every submission you can see, counted by form and by department.'
              : 'Your own submissions and your appraiser’s, newest first.'}
          </p>
        </div>
      </header>

      {submissions.result.state === 'loading' && <p className="muted">Loading submissions...</p>}
      {submissions.result.state === 'error' && (
        <p className="error">Could not load submissions — {submissions.result.message}</p>
      )}

      {submissions.result.state === 'ready' && rows.length === 0 && (
        <section className="panel">
          <p className="muted">Nothing submitted yet.</p>
          <button type="button" className="button" onClick={() => navigate('/forms')}>
            Open my form
          </button>
        </section>
      )}

      {rows.length > 0 && (
        <>
          <section className="stats" aria-label="Submission summary">
            <article className="stat">
              <span className="stat__label">Submissions</span>
              <strong className="stat__value">{rows.length}</strong>
            </article>
            <article className="stat">
              <span className="stat__label">Forms</span>
              <strong className="stat__value">{formStats.length}</strong>
            </article>
            <article className="stat">
              <span className="stat__label">Departments</span>
              <strong className="stat__value">{departmentStats.length}</strong>
            </article>
          </section>

          {isOversight && departmentStats.length > 0 && (
            <section className="panel" aria-labelledby="by-department-heading">
              <h2 id="by-department-heading">By department</h2>
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">Department</th>
                    <th scope="col">Submissions</th>
                    <th scope="col">Share</th>
                  </tr>
                </thead>
                <tbody>
                  {departmentStats.map(([department, count]) => (
                    <tr key={department}>
                      <th scope="row">{department}</th>
                      <td>{count}</td>
                      <td>
                        <span
                          className="bar"
                          role="img"
                          aria-label={`${count} of ${widest}`}
                          style={{ width: `${Math.round((count / widest) * 100)}%` }}
                        />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          )}

          <section className="panel" aria-labelledby="by-form-heading">
            <h2 id="by-form-heading">By form</h2>
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">Form</th>
                  <th scope="col">Submissions</th>
                </tr>
              </thead>
              <tbody>
                {formStats.map(([key, count]) => (
                  <tr key={key}>
                    <th scope="row">{key}</th>
                    <td>{count}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>

          <section className="panel" aria-labelledby="all-heading">
            <h2 id="all-heading">All submissions</h2>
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
                {[...rows]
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
        </>
      )}
    </>
  )
}
