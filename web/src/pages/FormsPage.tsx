import { listTemplates } from '../api/client'
import { useAsync } from '../hooks/useAsync'
import { navigate } from '../router'

export function FormsPage() {
  const templates = useAsync(listTemplates, [])

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Forms</p>
          <h1>Your appraisal form</h1>
          <p className="muted">
            The form assigned to you. It is versioned and scored; you do not choose between forms.
          </p>
        </div>
      </header>

      {templates.result.state === 'loading' && <p className="muted">Loading forms...</p>}
      {templates.result.state === 'error' && (
        <p className="error">Could not load forms — {templates.result.message}</p>
      )}

      {templates.result.state === 'ready' && templates.result.data.length === 0 && (
        <section className="panel">
          <p className="muted">
            No form is assigned to you yet. An administrator assigns one from the Users tab.
          </p>
        </section>
      )}

      {templates.result.state === 'ready' && (
        <div className="cards">
          {templates.result.data.map((template) => (
            <article key={template.id} className="card">
              <div className="card__head">
                <h2>{template.title}</h2>
                <span className={template.status === 'Published' ? 'badge badge--ok' : 'badge'}>
                  {template.status}
                </span>
              </div>
              <p className="muted">{template.description || 'No description.'}</p>
              <dl className="card__facts">
                <div>
                  <dt>Key</dt>
                  <dd>{template.key}</dd>
                </div>
                <div>
                  <dt>Version</dt>
                  <dd>v{template.version}</dd>
                </div>
                <div>
                  <dt>Questions</dt>
                  <dd>{template.fieldCount}</dd>
                </div>
              </dl>
              <button
                type="button"
                className="button"
                disabled={template.status !== 'Published'}
                onClick={() => navigate(`/forms/${template.id}`)}
              >
                {template.status === 'Published' ? 'Open assessment' : 'Not open'}
              </button>
            </article>
          ))}
        </div>
      )}
    </>
  )
}
