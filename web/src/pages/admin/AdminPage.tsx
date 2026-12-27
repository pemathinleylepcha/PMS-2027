import { useState } from 'react'
import { useAuth } from '../../auth/context'
import { AutomationTab } from './AutomationTab'
import { CampaignsTab } from './CampaignsTab'
import { FormsTab } from './FormsTab'
import { UsersTab } from './UsersTab'

const tabs = [
  { id: 'users', label: 'Users' },
  { id: 'forms', label: 'Forms' },
  { id: 'campaigns', label: 'Campaigns' },
  { id: 'automation', label: 'Email automation' },
] as const

type TabId = (typeof tabs)[number]['id']

export function AdminPage() {
  const { state } = useAuth()
  const user = state.status === 'signed-in' ? state.user : null
  const [tab, setTab] = useState<TabId>('users')

  const canWrite = user?.roles.some((role) => role === 'Administrator' || role === 'Hr') ?? false

  if (!canWrite) {
    return (
      <section className="panel">
        <h1>Administration</h1>
        <p className="muted">
          This area is for HR officers and administrators. Your roles are {user?.roles.join(', ') || 'none'}.
        </p>
      </section>
    )
  }

  return (
    <>
      <header className="page__head">
        <div>
          <p className="eyebrow">Administration</p>
          <h1>Control centre</h1>
          <p className="muted">People, forms, appraisal rounds and the email that drives them.</p>
        </div>
      </header>

      <nav className="tabs" aria-label="Administration sections">
        {tabs.map((item) => (
          <button
            key={item.id}
            type="button"
            className={tab === item.id ? 'tabs__tab is-active' : 'tabs__tab'}
            aria-current={tab === item.id ? 'page' : undefined}
            onClick={() => setTab(item.id)}
          >
            {item.label}
          </button>
        ))}
      </nav>

      {tab === 'users' && <UsersTab canWrite={canWrite} />}
      {tab === 'forms' && <FormsTab />}
      {tab === 'campaigns' && <CampaignsTab />}
      {tab === 'automation' && <AutomationTab />}
    </>
  )
}
