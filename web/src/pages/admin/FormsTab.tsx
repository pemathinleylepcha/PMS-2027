import { useState } from 'react'
import { archiveTemplate, listTemplates, publishTemplate, type FormTemplateSummary } from '../../api/client'
import { useAsync } from '../../hooks/useAsync'
import { formatDateTime } from '../../lib/format'
import { navigate } from '../../router'

export function FormsTab() {
  const templates = useAsync(listTemplates, [])
  const [busy, setBusy] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const run = async (template: FormTemplateSummary, action: 'publish' | 'archive') => {
    setBusy(template.id)
    setError(null)
    setMessage(null)

    try {
      if (action === 'publish') {
        await publishTemplate(template.id)
        setMessage(`Published ${template.title} v${template.version}.`)
      } else {
        await archiveTemplate(template.id)
        setMessage(`Archived ${template.title} v${template.version}.`)
      }

      templates.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'The template could not be changed.')
    } finally {
      setBusy(null)
    }
  }

  const published = templates.result.state === 'ready'
    ? templates.result.data.filter((template) => template.status === 'Published').length
    : null
  const drafts = templates.result.state === 'ready'
    ? templates.result.data.filter((template) => template.status === 'Draft').length
    : null
  const archived = templates.result.state === 'ready'
    ? templates.result.data.filter((template) => template.status === 'Archived').length
    : null

  return (
    <>
      <section className="stats" aria-label="Form summary">
        <article className="stat">
          <span className="stat__label">Templates</span>
          <strong className="stat__value">
            {templates.result.state === 'ready' ? templates.result.data.length : '—'}
          </strong>
          <span className="stat__hint">Every version ever created</span>
        </article>
        <article className="stat">
          <span className="stat__label">Published</span>
          <strong className="stat__value">{published ?? '—'}</strong>
          <span className="stat__hint">Visible to faculty</span>
        </article>
        <article className="stat">
          <span className="stat__label">Drafts</span>
          <strong className="stat__value">{drafts ?? '—'}</strong>
          <span className="stat__hint">Not yet released</span>
        </article>
        <article className="stat">
          <span className="stat__label">Archived</span>
          <strong className="stat__value">{archived ?? '—'}</strong>
          <span className="stat__hint">Retired versions</span>
        </article>
      </section>

      {message && <p className="notice notice--success">{message}</p>}
      {error && <p className="error">{error}</p>}

      <section className="panel" aria-labelledby="templates-heading">
        <div className="panel__head">
          <h2 id="templates-heading">Templates</h2>
          <span className="muted">Publishing makes a template available to every assigned person.</span>
        </div>

        {templates.result.state === 'loading' && <p className="muted">Loading templates...</p>}
        {templates.result.state === 'error' && (
          <p className="error">Could not load templates — {templates.result.message}</p>
        )}
        {templates.result.state === 'ready' && templates.result.data.length === 0 && (
          <p className="muted">No templates yet.</p>
        )}
        {templates.result.state === 'ready' && templates.result.data.length > 0 && (
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Title</th>
                <th scope="col">Key</th>
                <th scope="col">Version</th>
                <th scope="col">Status</th>
                <th scope="col">Questions</th>
                <th scope="col">Published</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {templates.result.data.map((template) => (
                <tr key={template.id}>
                  <th scope="row">{template.title}</th>
                  <td>{template.key}</td>
                  <td>v{template.version}</td>
                  <td>
                    <span className={template.status === 'Published' ? 'badge badge--ok' : 'badge'}>
                      {template.status}
                    </span>
                  </td>
                  <td>{template.fieldCount}</td>
                  <td>
                    {template.publishedAt ? formatDateTime(template.publishedAt) : <span className="muted">—</span>}
                  </td>
                  <td className="table__actions">
                    {template.status === 'Draft' && (
                      <button
                        type="button"
                        className="link"
                        disabled={busy === template.id}
                        onClick={() => void run(template, 'publish')}
                      >
                        Publish
                      </button>
                    )}
                    {template.status === 'Published' && (
                      <>
                        <button
                          type="button"
                          className="link"
                          onClick={() => navigate(`/forms/${template.id}`)}
                        >
                          Preview
                        </button>
                        <button
                          type="button"
                          className="link"
                          disabled={busy === template.id}
                          onClick={() => void run(template, 'archive')}
                        >
                          Archive
                        </button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </>
  )
}
