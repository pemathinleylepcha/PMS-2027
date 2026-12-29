import { useMemo, useState } from 'react'
import {
  assignForm,
  assignFormBulk,
  createUser,
  deleteUser,
  downloadAssignmentTemplate,
  downloadUserImportTemplate,
  getUserStats,
  importUsersBulk,
  listRoles,
  listTemplates,
  listUsers,
  updateUser,
  type AssignFormBody,
  type CreateUserBody,
  type DirectoryUser,
} from '../../api/client'
import { useAsync } from '../../hooks/useAsync'
import { formatDateTime } from '../../lib/format'

const emptyForm = {
  email: '',
  firstName: '',
  middleName: '',
  lastName: '',
  employeeNumber: '',
  department: '',
  designation: '',
  phone: '',
  mapperCode: '',
  reportsToUserId: '',
  roles: [] as string[],
}

const emptyAssign = {
  templateId: '',
  mapperCode: '',
  department: '',
}

export function UsersTab({ canWrite }: { canWrite: boolean }) {
  const users = useAsync(listUsers, [])
  const stats = useAsync(getUserStats, [])
  const roles = useAsync(listRoles, [])
  const templates = useAsync(listTemplates, [])
  const [search, setSearch] = useState('')
  const [form, setForm] = useState(emptyForm)
  const [editing, setEditing] = useState<DirectoryUser | null>(null)
  const [assign, setAssign] = useState(emptyAssign)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const rows = useMemo(() => {
    if (users.result.state !== 'ready') {
      return []
    }

    const needle = search.trim().toLowerCase()

    return needle.length === 0
      ? users.result.data
      : users.result.data.filter((user) =>
          [user.fullName, user.email, user.employeeNumber, user.department, user.designation, ...user.roles]
            .join(' ')
            .toLowerCase()
            .includes(needle),
        )
  }, [users.result, search])

  const onToggleRole = (role: string) => {
    setForm((current) => ({
      ...current,
      roles: current.roles.includes(role)
        ? current.roles.filter((item) => item !== role)
        : [...current.roles, role],
    }))
  }

  const onCreate = async (event: React.FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setMessage(null)

    const body: CreateUserBody = {
      email: form.email.trim(),
      firstName: form.firstName.trim(),
      middleName: form.middleName.trim() || null,
      lastName: form.lastName.trim(),
      employeeNumber: form.employeeNumber.trim() || null,
      department: form.department.trim() || null,
      designation: form.designation.trim() || null,
      phone: form.phone.trim() || null,
      photoPath: null,
      reportsToUserId: form.reportsToUserId || null,
      appraiserUserId: null,
      reviewerUserId: null,
      assignedFormKey: null,
      assignedFormTemplateId: null,
      mapperCode: form.mapperCode.trim() || null,
      markingDataPath: null,
      isActive: true,
      roles: form.roles,
    }

    try {
      const created = await createUser(body)
      setMessage(`Created ${created.fullName} (${created.email}).`)
      setForm(emptyForm)
      users.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not create the person.')
    } finally {
      setBusy(false)
    }
  }

  const onSaveEdit = async (event: React.FormEvent) => {
    event.preventDefault()

    if (!editing) {
      return
    }

    setBusy(true)
    setError(null)
    setMessage(null)

    try {
      const saved = await updateUser(editing.id, {
        firstName: editing.firstName.trim(),
        middleName: editing.middleName.trim() || null,
        lastName: editing.lastName.trim(),
        employeeNumber: editing.employeeNumber.trim() || null,
        department: editing.department.trim() || null,
        designation: editing.designation.trim() || null,
        phone: editing.phone.trim() || null,
        photoPath: editing.photoPath,
        reportsToUserId: editing.reportsToUserId,
        appraiserUserId: editing.appraiserUserId,
        reviewerUserId: editing.reviewerUserId,
        assignedFormKey: editing.assignedFormKey,
        assignedFormTemplateId: editing.assignedFormTemplateId,
        mapperCode: editing.mapperCode,
        markingDataPath: editing.markingDataPath,
        isActive: editing.isActive,
        roles: editing.roles,
      })

      setMessage(`Saved ${saved.fullName}.`)
      setEditing(null)
      users.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not save the person.')
    } finally {
      setBusy(false)
    }
  }

  const onAssign = async (event: React.FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setMessage(null)

    const template = templates.result.state === 'ready'
      ? templates.result.data.find((item) => item.id === assign.templateId)
      : undefined

    if (!template) {
      setError('Choose a form to assign.')
      setBusy(false)
      return
    }

    const body: AssignFormBody = {
      templateId: template.id,
      formKey: template.key,
      userIds: null,
      mapperCode: assign.mapperCode.trim() || null,
      department: assign.department.trim() || null,
    }

    try {
      const result = await assignForm(body)
      setMessage(
        `Assigned ${template.title} to ${result.assigned} of ${result.matched} matched people` +
          (result.unchanged > 0 ? ` (${result.unchanged} already had it).` : '.'),
      )
      users.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not assign the form.')
    } finally {
      setBusy(false)
    }
  }

  const onBulkAssign = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]

    if (!file) {
      return
    }

    setBusy(true)
    setError(null)
    setMessage(null)

    try {
      const result = await assignFormBulk(file)
      const refused =
        result.failures.length > 0
          ? ` ${result.failures.length} row(s) refused: ` +
            result.failures
              .slice(0, 3)
              .map((item) => `row ${item.row} (${item.email}): ${item.reason}`)
              .join('; ')
          : ''

      setMessage(
        `Sheet applied: ${result.assigned} assigned, ${result.unchanged} unchanged of ${result.matched} matched.${refused}`,
      )
      users.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not apply the sheet.')
    } finally {
      event.target.value = ''
      setBusy(false)
    }
  }

  const onDownloadTemplate = async () => {
    setError(null)

    try {
      await downloadAssignmentTemplate()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not download the template.')
    }
  }

  const onImportUsers = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]

    if (!file) {
      return
    }

    setBusy(true)
    setError(null)
    setMessage(null)

    try {
      const result = await importUsersBulk(file)
      const refused =
        result.failures.length > 0
          ? ` ${result.failures.length} row(s) refused: ` +
            result.failures
              .slice(0, 3)
              .map((item) => `row ${item.row} (${item.email}): ${item.reason}`)
              .join('; ')
          : ''

      setMessage(
        `Sheet imported: ${result.created} created, ${result.updated} updated, ${result.unchanged} unchanged.${refused}`,
      )
      users.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not import the sheet.')
    } finally {
      event.target.value = ''
      setBusy(false)
    }
  }

  const onDownloadImportTemplate = async () => {
    setError(null)

    try {
      await downloadUserImportTemplate()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not download the template.')
    }
  }

  const onDelete = async (user: DirectoryUser) => {    if (!window.confirm(`Remove ${user.fullName} from the directory?`)) {
      return
    }

    setError(null)
    setMessage(null)

    try {
      await deleteUser(user.id)
      setMessage(`Removed ${user.fullName}.`)
      users.reload()
      stats.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not remove the person.')
    }
  }

  return (
    <>
      <section className="stats" aria-label="Directory summary">
        <article className="stat">
          <span className="stat__label">People</span>
          <strong className="stat__value">{stats.result.state === 'ready' ? stats.result.data.total : '—'}</strong>
          <span className="stat__hint">
            {stats.result.state === 'ready' ? `${stats.result.data.active} active` : 'Loading'}
          </span>
        </article>
        <article className="stat">
          <span className="stat__label">With a manager</span>
          <strong className="stat__value">
            {stats.result.state === 'ready' ? stats.result.data.withManager : '—'}
          </strong>
          <span className="stat__hint">
            {stats.result.state === 'ready' ? `${stats.result.data.withoutManager} at the top` : 'Loading'}
          </span>
        </article>
        <article className="stat">
          <span className="stat__label">Never signed in</span>
          <strong className="stat__value">
            {stats.result.state === 'ready' ? stats.result.data.neverSignedIn : '—'}
          </strong>
          <span className="stat__hint">Invitation still pending</span>
        </article>
        <article className="stat">
          <span className="stat__label">Faculty</span>
          <strong className="stat__value">
            {stats.result.state === 'ready' ? (stats.result.data.byRole.Faculty ?? 0) : '—'}
          </strong>
          <span className="stat__hint">Self-appraising</span>
        </article>
      </section>

      {message && <p className="notice notice--success">{message}</p>}
      {error && <p className="error">{error}</p>}

      <section className="panel" aria-labelledby="directory-heading">
        <div className="panel__head">
          <h2 id="directory-heading">Directory</h2>
          <input
            type="search"
            className="admin-search"
            placeholder="Search name, email, department, role"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            aria-label="Search the directory"
          />
        </div>

        {users.result.state === 'loading' && <p className="muted">Loading people...</p>}
        {users.result.state === 'error' && (
          <p className="error">Could not load the directory — {users.result.message}</p>
        )}
        {users.result.state === 'ready' && rows.length === 0 && (
          <p className="muted">Nobody matches that search.</p>
        )}
        {rows.length > 0 && (
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Employee no.</th>
                <th scope="col">Department</th>
                <th scope="col">Roles</th>
                <th scope="col">Form</th>
                <th scope="col">Last sign-in</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {rows.slice(0, 200).map((user) => (
                <tr key={user.id}>
                  <th scope="row">
                    <span className="avatar" aria-hidden="true">
                      {user.initials}
                    </span>
                    {user.fullName}
                    <span className="admin-sub">{user.email}</span>
                  </th>
                  <td>{user.employeeNumber || <span className="muted">—</span>}</td>
                  <td>{user.department || <span className="muted">—</span>}</td>
                  <td>
                    {user.roles.map((role) => (
                      <span key={role} className="tag">
                        {role}
                      </span>
                    ))}
                  </td>
                  <td>
                    {user.assignedFormKey ? (
                      <span className="tag tag--form">{user.assignedFormKey}</span>
                    ) : (
                      <span className="muted">—</span>
                    )}
                  </td>
                  <td>
                    {user.lastLoginAt ? formatDateTime(user.lastLoginAt) : <span className="muted">Never</span>}
                  </td>
                  <td className="table__actions">
                    {canWrite && (
                      <>
                        <button type="button" className="link" onClick={() => setEditing({ ...user })}>
                          Edit
                        </button>
                        <button type="button" className="link" onClick={() => void onDelete(user)}>
                          Remove
                        </button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
        {rows.length > 200 && <p className="muted">Showing the first 200 of {rows.length}. Narrow the search.</p>}
      </section>

      {canWrite && (
        <section className="panel" aria-labelledby="assign-form-heading">
          <div className="panel__head">
            <h2 id="assign-form-heading">Assign a form</h2>
            <span className="muted">
              Sets the form on everyone matching the filter. Leave both filters empty to assign to everyone.
            </span>
          </div>

          <form className="admin-form" onSubmit={(event) => void onAssign(event)}>
            <label className="field">
              <span className="field__label">Form</span>
              <select
                required
                value={assign.templateId}
                onChange={(event) => setAssign({ ...assign, templateId: event.target.value })}
              >
                <option value="">Choose a form</option>
                {templates.result.state === 'ready' &&
                  templates.result.data.map((template) => (
                    <option key={template.id} value={template.id}>
                      {template.title} — {template.key} (v{template.version}, {template.status})
                    </option>
                  ))}
              </select>
            </label>
            <label className="field">
              <span className="field__label">Mapper code</span>
              <input
                list="mapper-codes"
                value={assign.mapperCode}
                placeholder="Any mapper code, e.g. NCAP001"
                onChange={(event) => setAssign({ ...assign, mapperCode: event.target.value })}
              />
              <datalist id="mapper-codes">
                {templates.result.state === 'ready' &&
                  templates.result.data.map((template) => (
                    <option key={template.id} value={template.key.toUpperCase()} />
                  ))}
              </datalist>
            </label>
            <label className="field">
              <span className="field__label">Department</span>
              <input
                value={assign.department}
                placeholder="Any department"
                onChange={(event) => setAssign({ ...assign, department: event.target.value })}
              />
            </label>

            <div className="admin-form__actions">
              <button type="submit" className="button" disabled={busy || assign.templateId === ''}>
                {busy ? 'Assigning...' : 'Assign form'}
              </button>
            </div>
          </form>

          <div className="admin-form">
            <label className="field">
              <span className="field__label">Bulk sheet (.csv or .xlsx)</span>
              <input
                type="file"
                accept=".csv,.xlsx"
                disabled={busy}
                onChange={(event) => void onBulkAssign(event)}
              />
              <span className="muted">
                Columns: email, mapperCode, formKey. Each row sets that person&apos;s form; a refused row is
                reported and the rest still apply.
              </span>
            </label>

            <div className="admin-form__actions">
              <button type="button" className="button button--ghost" onClick={() => void onDownloadTemplate()}>
                Download template
              </button>
            </div>
          </div>
        </section>
      )}

      {canWrite && (
        <section className="panel" aria-labelledby="import-users-heading">
          <div className="panel__head">
            <h2 id="import-users-heading">Import people</h2>
            <span className="muted">
              Creates or updates people by email, so the same sheet can be run again without duplicating
              anybody. Columns: email, firstName, lastName and any of middleName, employeeNumber,
              department, designation, phone, roles, mapperCode, assignedFormKey, appraiserEmail,
              reviewerEmail, reportsToEmail, isActive.
            </span>
          </div>

          <div className="admin-form">
            <label className="field">
              <span className="field__label">Import sheet (.csv or .xlsx)</span>
              <input
                type="file"
                accept=".csv,.xlsx"
                disabled={busy}
                onChange={(event) => void onImportUsers(event)}
              />
              <span className="muted">
                A refused row is reported with its line number and the rest still apply.
              </span>
            </label>

            <div className="admin-form__actions">
              <button
                type="button"
                className="button button--ghost"
                onClick={() => void onDownloadImportTemplate()}
              >
                Download import template
              </button>
            </div>
          </div>
        </section>
      )}

      {canWrite && (
        <section className="panel" aria-labelledby="create-user-heading">
          <div className="panel__head">
            <h2 id="create-user-heading">Add a person</h2>
            <span className="muted">The email is the sign-in identity and cannot be changed later.</span>
          </div>

          <form className="admin-form" onSubmit={(event) => void onCreate(event)}>
            <label className="field">
              <span className="field__label">Email</span>
              <input
                type="email"
                required
                value={form.email}
                onChange={(event) => setForm({ ...form, email: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">First name</span>
              <input
                required
                value={form.firstName}
                onChange={(event) => setForm({ ...form, firstName: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Middle name</span>
              <input
                value={form.middleName}
                onChange={(event) => setForm({ ...form, middleName: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Last name</span>
              <input
                required
                value={form.lastName}
                onChange={(event) => setForm({ ...form, lastName: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Mapper code</span>
              <input
                value={form.mapperCode}
                placeholder="e.g. NCAP001"
                onChange={(event) => setForm({ ...form, mapperCode: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Employee number</span>
              <input
                value={form.employeeNumber}
                onChange={(event) => setForm({ ...form, employeeNumber: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Department</span>
              <input
                value={form.department}
                onChange={(event) => setForm({ ...form, department: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Designation</span>
              <input
                value={form.designation}
                onChange={(event) => setForm({ ...form, designation: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Phone</span>
              <input
                value={form.phone}
                onChange={(event) => setForm({ ...form, phone: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Reports to</span>
              <select
                value={form.reportsToUserId}
                onChange={(event) => setForm({ ...form, reportsToUserId: event.target.value })}
              >
                <option value="">Nobody (top of the tree)</option>
                {users.result.state === 'ready' &&
                  users.result.data.map((user) => (
                    <option key={user.id} value={user.id}>
                      {user.fullName} — {user.designation || user.email}
                    </option>
                  ))}
              </select>
            </label>

            <fieldset className="field admin-roles">
              <legend className="field__label">Roles</legend>
              {roles.result.state === 'ready' &&
                roles.result.data.map((role) => (
                  <label key={role} className="checkbox">
                    <input
                      type="checkbox"
                      checked={form.roles.includes(role)}
                      onChange={() => onToggleRole(role)}
                    />
                    <span>{role}</span>
                  </label>
                ))}
            </fieldset>

            <div className="admin-form__actions">
              <button type="submit" className="button" disabled={busy || form.roles.length === 0}>
                {busy ? 'Creating...' : 'Create person'}
              </button>
            </div>
          </form>
        </section>
      )}

      {editing && (
        <section className="panel" aria-labelledby="edit-user-heading">
          <div className="panel__head">
            <h2 id="edit-user-heading">Edit {editing.fullName}</h2>
            <span className="muted">{editing.email} — the email cannot be changed.</span>
          </div>

          <form className="admin-form" onSubmit={(event) => void onSaveEdit(event)}>
            <label className="field">
              <span className="field__label">First name</span>
              <input
                required
                value={editing.firstName}
                onChange={(event) => setEditing({ ...editing, firstName: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Middle name</span>
              <input
                value={editing.middleName}
                onChange={(event) => setEditing({ ...editing, middleName: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Last name</span>
              <input
                required
                value={editing.lastName}
                onChange={(event) => setEditing({ ...editing, lastName: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Employee number</span>
              <input
                value={editing.employeeNumber}
                onChange={(event) => setEditing({ ...editing, employeeNumber: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Department</span>
              <input
                value={editing.department}
                onChange={(event) => setEditing({ ...editing, department: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Designation</span>
              <input
                value={editing.designation}
                onChange={(event) => setEditing({ ...editing, designation: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Phone</span>
              <input
                value={editing.phone}
                onChange={(event) => setEditing({ ...editing, phone: event.target.value })}
              />
            </label>
            <label className="field">
              <span className="field__label">Mapper code</span>
              <input
                value={editing.mapperCode ?? ''}
                placeholder="e.g. NCAP001"
                onChange={(event) => setEditing({ ...editing, mapperCode: event.target.value || null })}
              />
            </label>
            <label className="field">
              <span className="field__label">Reports to</span>
              <select
                value={editing.reportsToUserId ?? ''}
                onChange={(event) =>
                  setEditing({ ...editing, reportsToUserId: event.target.value || null })
                }
              >
                <option value="">Nobody (top of the tree)</option>
                {users.result.state === 'ready' &&
                  users.result.data
                    .filter((user) => user.id !== editing.id)
                    .map((user) => (
                      <option key={user.id} value={user.id}>
                        {user.fullName} — {user.designation || user.email}
                      </option>
                    ))}
              </select>
            </label>
            <label className="field">
              <span className="field__label">Appraiser</span>
              <select
                value={editing.appraiserUserId ?? ''}
                onChange={(event) =>
                  setEditing({ ...editing, appraiserUserId: event.target.value || null })
                }
              >
                <option value="">Not set</option>
                {users.result.state === 'ready' &&
                  users.result.data
                    .filter((user) => user.id !== editing.id)
                    .map((user) => (
                      <option key={user.id} value={user.id}>
                        {user.fullName} — {user.designation || user.email}
                      </option>
                    ))}
              </select>
            </label>
            <label className="field">
              <span className="field__label">Assigned form</span>
              <select
                value={editing.assignedFormTemplateId ?? ''}
                onChange={(event) => {
                  const chosen = templates.result.state === 'ready'
                    ? templates.result.data.find((item) => item.id === event.target.value)
                    : undefined

                  setEditing({
                    ...editing,
                    assignedFormTemplateId: chosen?.id ?? null,
                    assignedFormKey: chosen?.key ?? null,
                  })
                }}
              >
                <option value="">No form</option>
                {templates.result.state === 'ready' &&
                  templates.result.data.map((template) => (
                    <option key={template.id} value={template.id}>
                      {template.title} — {template.key}
                    </option>
                  ))}
              </select>
            </label>

            <fieldset className="field admin-roles">
              <legend className="field__label">Roles</legend>
              {roles.result.state === 'ready' &&
                roles.result.data.map((role) => (
                  <label key={role} className="checkbox">
                    <input
                      type="checkbox"
                      checked={editing.roles.includes(role)}
                      onChange={() =>
                        setEditing({
                          ...editing,
                          roles: editing.roles.includes(role)
                            ? editing.roles.filter((item) => item !== role)
                            : [...editing.roles, role],
                        })
                      }
                    />
                    <span>{role}</span>
                  </label>
                ))}
            </fieldset>

            <label className="checkbox">
              <input
                type="checkbox"
                checked={editing.isActive}
                onChange={(event) => setEditing({ ...editing, isActive: event.target.checked })}
              />
              <span>Active</span>
            </label>

            <div className="admin-form__actions">
              <button type="submit" className="button" disabled={busy || editing.roles.length === 0}>
                {busy ? 'Saving...' : 'Save changes'}
              </button>
              <button type="button" className="link" onClick={() => setEditing(null)}>
                Cancel
              </button>
            </div>
          </form>
        </section>
      )}
    </>
  )
}
