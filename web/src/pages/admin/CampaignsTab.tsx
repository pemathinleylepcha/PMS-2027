import { useState } from 'react'
import {
  cancelCampaign,
  createCampaign,
  deleteCampaign,
  getCampaignStats,
  launchCampaign,
  listCampaigns,
  listTemplates,
  listUsers,
  type Campaign,
  type CampaignAudienceKind,
  type CampaignBody,
} from '../../api/client'
import { useAsync } from '../../hooks/useAsync'
import { formatDateTime } from '../../lib/format'

const audienceLabels: Record<CampaignAudienceKind, string> = {
  Everyone: 'Everyone in the directory',
  Role: 'Everyone holding a role',
  Department: 'Everyone in a department',
  SubtreeOf: 'A manager and everyone below them',
}

const emptyForm = {
  name: '',
  description: '',
  templateId: '',
  audienceKind: 'Role' as CampaignAudienceKind,
  audienceValue: 'Faculty',
  dueDate: '',
}

export function CampaignsTab() {
  const campaigns = useAsync(listCampaigns, [])
  const stats = useAsync(getCampaignStats, [])
  const templates = useAsync(listTemplates, [])
  const users = useAsync(listUsers, [])
  const [form, setForm] = useState(emptyForm)
  const [busy, setBusy] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const onCreate = async (event: React.FormEvent) => {
    event.preventDefault()
    setBusy('create')
    setError(null)
    setMessage(null)

    const body: CampaignBody = {
      name: form.name.trim(),
      description: form.description.trim() || null,
      templateId: form.templateId || null,
      audienceKind: form.audienceKind,
      audienceValue: form.audienceValue.trim() || null,
      scheduledAt: null,
      dueDate: form.dueDate || null,
    }

    try {
      const created = await createCampaign(body)
      setMessage(`Created "${created.name}" as a ${created.status.toLowerCase()} campaign.`)
      setForm(emptyForm)
      campaigns.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not create the campaign.')
    } finally {
      setBusy(null)
    }
  }

  const onLaunch = async (campaign: Campaign) => {
    if (!window.confirm(`Send "${campaign.name}" to its audience now?`)) {
      return
    }

    setBusy(campaign.id)
    setError(null)
    setMessage(null)

    try {
      const result = await launchCampaign(campaign.id)
      setMessage(
        `"${campaign.name}" sent to ${result.recipients} people — ${result.sent} delivered, ${result.failed} failed.`,
      )
      campaigns.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not launch the campaign.')
    } finally {
      setBusy(null)
    }
  }

  const onCancel = async (campaign: Campaign) => {
    const reason = window.prompt(`Why is "${campaign.name}" being cancelled?`, '')

    if (reason === null) {
      return
    }

    setBusy(campaign.id)
    setError(null)
    setMessage(null)

    try {
      await cancelCampaign(campaign.id, reason.trim() || null)
      setMessage(`Cancelled "${campaign.name}".`)
      campaigns.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not cancel the campaign.')
    } finally {
      setBusy(null)
    }
  }

  const onDelete = async (campaign: Campaign) => {
    if (!window.confirm(`Delete "${campaign.name}"? This cannot be undone.`)) {
      return
    }

    setBusy(campaign.id)
    setError(null)
    setMessage(null)

    try {
      await deleteCampaign(campaign.id)
      setMessage(`Deleted "${campaign.name}".`)
      campaigns.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not delete the campaign.')
    } finally {
      setBusy(null)
    }
  }

  const audienceOptions = () => {
    if (form.audienceKind === 'Role') {
      return ['Faculty', 'Appraiser', 'Reviewer', 'Hod', 'Dean', 'Hr', 'ViceChancellor', 'Administrator']
    }

    if (form.audienceKind === 'Department') {
      const departments =
        users.result.state === 'ready'
          ? [...new Set(users.result.data.map((user) => user.department).filter((name) => name.length > 0))].sort()
          : []

      return departments.length > 0 ? departments : ['Computer Science', 'Management', 'Commerce']
    }

    return []
  }

  return (
    <>
      <section className="stats" aria-label="Campaign summary">
        <article className="stat">
          <span className="stat__label">Campaigns</span>
          <strong className="stat__value">{stats.result.state === 'ready' ? stats.result.data.total : '—'}</strong>
          <span className="stat__hint">
            {stats.result.state === 'ready' ? `${stats.result.data.completed} completed` : 'Loading'}
          </span>
        </article>
        <article className="stat">
          <span className="stat__label">Invitations sent</span>
          <strong className="stat__value">
            {stats.result.state === 'ready' ? stats.result.data.invitationsSent : '—'}
          </strong>
          <span className="stat__hint">Across every round</span>
        </article>
        <article className="stat">
          <span className="stat__label">Drafts</span>
          <strong className="stat__value">{stats.result.state === 'ready' ? stats.result.data.draft : '—'}</strong>
          <span className="stat__hint">Not launched yet</span>
        </article>
        <article className="stat">
          <span className="stat__label">Automation rules</span>
          <strong className="stat__value">
            {stats.result.state === 'ready' ? stats.result.data.automationRules : '—'}
          </strong>
          <span className="stat__hint">
            {stats.result.state === 'ready' ? `${stats.result.data.automationEnabled} enabled` : 'Loading'}
          </span>
        </article>
      </section>

      {message && <p className="notice notice--success">{message}</p>}
      {error && <p className="error">{error}</p>}

      <section className="panel" aria-labelledby="campaigns-heading">
        <div className="panel__head">
          <h2 id="campaigns-heading">Appraisal rounds</h2>
          <span className="muted">The audience is resolved when you launch, not when you draft.</span>
        </div>

        {campaigns.result.state === 'loading' && <p className="muted">Loading campaigns...</p>}
        {campaigns.result.state === 'error' && (
          <p className="error">Could not load campaigns — {campaigns.result.message}</p>
        )}
        {campaigns.result.state === 'ready' && campaigns.result.data.length === 0 && (
          <p className="muted">No campaigns yet. Create one below.</p>
        )}
        {campaigns.result.state === 'ready' && campaigns.result.data.length > 0 && (
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Audience</th>
                <th scope="col">Status</th>
                <th scope="col">Recipients</th>
                <th scope="col">Sent</th>
                <th scope="col">Due</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {campaigns.result.data.map((campaign) => (
                <tr key={campaign.id}>
                  <th scope="row">
                    {campaign.name}
                    {campaign.lastRunAt && (
                      <span className="admin-sub">Launched {formatDateTime(campaign.lastRunAt)}</span>
                    )}
                  </th>
                  <td>
                    {audienceLabels[campaign.audienceKind]}
                    {campaign.audienceValue && <span className="admin-sub">{campaign.audienceValue}</span>}
                  </td>
                  <td>
                    <span className={campaign.status === 'Completed' ? 'badge badge--ok' : 'badge'}>
                      {campaign.status}
                    </span>
                  </td>
                  <td>{campaign.recipientCount}</td>
                  <td>
                    {campaign.sentCount}
                    {campaign.failedCount > 0 && <span className="admin-sub">{campaign.failedCount} failed</span>}
                  </td>
                  <td>{campaign.dueDate ?? <span className="muted">—</span>}</td>
                  <td className="table__actions">
                    {(campaign.status === 'Draft' || campaign.status === 'Scheduled') && (
                      <>
                        <button
                          type="button"
                          className="link"
                          disabled={busy === campaign.id}
                          onClick={() => void onLaunch(campaign)}
                        >
                          Launch
                        </button>
                        <button
                          type="button"
                          className="link"
                          disabled={busy === campaign.id}
                          onClick={() => void onCancel(campaign)}
                        >
                          Cancel
                        </button>
                        <button
                          type="button"
                          className="link"
                          disabled={busy === campaign.id}
                          onClick={() => void onDelete(campaign)}
                        >
                          Delete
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

      <section className="panel" aria-labelledby="create-campaign-heading">
        <div className="panel__head">
          <h2 id="create-campaign-heading">New campaign</h2>
          <span className="muted">Draft it here, then launch when the audience is right.</span>
        </div>

        <form className="admin-form" onSubmit={(event) => void onCreate(event)}>
          <label className="field">
            <span className="field__label">Name</span>
            <input
              required
              value={form.name}
              onChange={(event) => setForm({ ...form, name: event.target.value })}
              placeholder="2026 annual appraisal"
            />
          </label>
          <label className="field">
            <span className="field__label">Form</span>
            <select
              value={form.templateId}
              onChange={(event) => setForm({ ...form, templateId: event.target.value })}
            >
              <option value="">No form — announcement only</option>
              {templates.result.state === 'ready' &&
                templates.result.data
                  .filter((template) => template.status === 'Published')
                  .map((template) => (
                    <option key={template.id} value={template.id}>
                      {template.title} v{template.version}
                    </option>
                  ))}
            </select>
          </label>
          <label className="field">
            <span className="field__label">Audience</span>
            <select
              value={form.audienceKind}
              onChange={(event) =>
                setForm({
                  ...form,
                  audienceKind: event.target.value as CampaignAudienceKind,
                  audienceValue: event.target.value === 'Role' ? 'Faculty' : '',
                })
              }
            >
              {(Object.keys(audienceLabels) as CampaignAudienceKind[]).map((kind) => (
                <option key={kind} value={kind}>
                  {audienceLabels[kind]}
                </option>
              ))}
            </select>
          </label>
          {form.audienceKind === 'SubtreeOf' ? (
            <label className="field">
              <span className="field__label">Manager</span>
              <select
                value={form.audienceValue}
                onChange={(event) => setForm({ ...form, audienceValue: event.target.value })}
              >
                <option value="">Choose a person</option>
                {users.result.state === 'ready' &&
                  users.result.data.map((user) => (
                    <option key={user.id} value={user.id}>
                      {user.fullName} — {user.designation || user.email}
                    </option>
                  ))}
              </select>
            </label>
          ) : (
            form.audienceKind !== 'Everyone' && (
              <label className="field">
                <span className="field__label">
                  {form.audienceKind === 'Role' ? 'Role' : 'Department'}
                </span>
                <select
                  value={form.audienceValue}
                  onChange={(event) => setForm({ ...form, audienceValue: event.target.value })}
                >
                  <option value="">Choose one</option>
                  {audienceOptions().map((option) => (
                    <option key={option} value={option}>
                      {option}
                    </option>
                  ))}
                </select>
              </label>
            )
          )}
          <label className="field">
            <span className="field__label">Due date</span>
            <input
              type="date"
              value={form.dueDate}
              onChange={(event) => setForm({ ...form, dueDate: event.target.value })}
            />
          </label>
          <label className="field field--wide">
            <span className="field__label">Message</span>
            <textarea
              rows={3}
              value={form.description}
              onChange={(event) => setForm({ ...form, description: event.target.value })}
              placeholder="Shown in the invitation email."
            />
          </label>

          <div className="admin-form__actions">
            <button type="submit" className="button" disabled={busy === 'create'}>
              {busy === 'create' ? 'Creating...' : 'Create campaign'}
            </button>
          </div>
        </form>
      </section>
    </>
  )
}
