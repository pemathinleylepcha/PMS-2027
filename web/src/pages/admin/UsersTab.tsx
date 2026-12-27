import { useMemo, useState } from 'react'
import {
  createUser,
  deleteUser,
  getUserStats,
  listRoles,
  listUsers,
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
  reportsToUserId: '',
  roles: [] as string[],
}

export function UsersTab({ canWrite }: { canWrite: boolean }) {
  const users = useAsync(listUsers, [])
  const stats = useAsync(getUserStats, [])
  const roles = useAsync(listRoles, [])
  const [search, setSearch] = useState('')
  const [form, setForm] = useState(emptyForm)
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

  const onDelete = async (user: DirectoryUser) => {
    if (!window.confirm(`Remove ${user.fullName} from the directory?`)) {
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
                <th scope="col">Last sign-in</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {rows.slice(0, 200).map((user) => (
                <tr key={user.id}>
                  <th scope="row">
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
                    {user.lastLoginAt ? formatDateTime(user.lastLoginAt) : <span className="muted">Never</span>}
                  </td>
                  <td className="table__actions">
                    {canWrite && (
                      <button type="button" className="link" onClick={() => void onDelete(user)}>
                        Remove
                      </button>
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
    </>
  )
}
