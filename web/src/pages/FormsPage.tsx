import { listAppraisals, listTemplates } from '../api/client'
import { useAsync } from '../hooks/useAsync'
import { formatScore } from '../lib/scoring'
import { navigate } from '../router'

export function FormsPage() {
  const templates = useAsync(listTemplates, [])
  const appraisals = useAsync(listAppraisals, [])

  const rows = templates.result.state === 'ready' ? templates.result.data : []
  const mine = appraisals.result.state === 'ready' ? appraisals.result.data : []
  const appraisalFor = (key: string) => mine.find((item) => item.templateKey === key) ?? null

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Forms</p>
          <h1>Your appraisal form</h1>
          <p className="muted">
            One form is assigned to you. You do not choose between forms, and it opens once.
          </p>
        </div>
      </header>

      {templates.result.state === 'loading' && <p className="muted">Loading forms...</p>}
      {templates.result.state === 'error' && (
        <p className="error">Could not load forms — {templates.result.message}</p>
      )}

      {templates.result.state === 'ready' && rows.length === 0 && (
        <section className="panel">
          <p className="muted">
            No form is assigned to you yet. An administrator assigns one before you can self-appraise.
          </p>
        </section>
      )}

      {rows.length > 0 && (
        <section className="panel">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Form</th>
                <th scope="col">Version</th>
                <th scope="col">Questions</th>
                <th scope="col">Self (A)</th>
                <th scope="col">Appraiser (B)</th>
                <th scope="col">Status</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {rows.map((template) => {
                const appraisal = appraisalFor(template.key)

                return (
                  <tr key={template.id}>
                    <td>
                      {template.title}
                      <span className="muted"> {template.key}</span>
                    </td>
                    <td>v{template.version}</td>
                    <td>{template.fieldCount}</td>
                    <td>{appraisal ? formatScore(appraisal.selfScore) : '—'}</td>
                    <td>
                      {appraisal && appraisal.appraiserScore !== null
                        ? formatScore(appraisal.appraiserScore)
                        : '—'}
                    </td>
                    <td>
                      <span className={appraisal ? 'badge badge--ok' : 'badge'}>
                        {appraisal ? appraisal.status : template.status}
                      </span>
                    </td>
                    <td className="table__actions">
                      {appraisal ? (
                        <button
                          type="button"
                          className="link"
                          onClick={() => navigate(`/appraisals/${appraisal.id}`)}
                        >
                          View appraisal
                        </button>
                      ) : (
                        <button
                          type="button"
                          className="button"
                          disabled={template.status !== 'Published'}
                          onClick={() => navigate(`/forms/${template.id}`)}
                        >
                          {template.status === 'Published' ? 'Self-appraise' : 'Not open'}
                        </button>
                      )}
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
