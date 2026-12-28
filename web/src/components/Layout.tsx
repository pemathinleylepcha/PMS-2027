import type { ReactNode } from 'react'
import { useAuth } from '../auth/context'
import { navigate, usePathname } from '../router'

const links: { href: string; label: string; roles?: string[]; hideFor?: string[] }[] = [
  { href: '/dashboard', label: 'Dashboard' },
  { href: '/forms', label: 'Forms' },
  { href: '/appraisals', label: 'Appraisals' },
  { href: '/submissions', label: 'Submissions', hideFor: ['Appraiser', 'Hod'] },
  { href: '/team', label: 'My team', roles: ['Appraiser', 'Hod', 'Dean', 'Hr', 'ViceChancellor', 'Administrator'] },
  { href: '/admin', label: 'Admin', roles: ['Administrator', 'Hr'] },
]

export function Layout({ children }: { children: ReactNode }) {
  const { state, signOut } = useAuth()
  const pathname = usePathname()
  const user = state.status === 'signed-in' ? state.user : null

  const onNavigate = (event: React.MouseEvent<HTMLAnchorElement>, href: string) => {
    event.preventDefault()
    navigate(href)
  }

  return (
    <div className="app">
      <header className="topbar">
        <a className="brand" href="/dashboard" onClick={(event) => onNavigate(event, '/dashboard')}>
          <span className="brand__mark">PMS</span>
          <span className="brand__text">
            <strong>PMS-2027</strong>
            <small>Faculty performance management</small>
          </span>
        </a>

        <nav className="nav" aria-label="Primary">
          {links
            .filter((link) => !link.roles || link.roles.some((role) => user?.roles.includes(role)))
            .filter((link) => !link.hideFor || !link.hideFor.some((role) => user?.roles.includes(role)))
            .map((link) => (
              <a
                key={link.href}
                href={link.href}
                className={pathname === link.href || pathname.startsWith(`${link.href}/`) ? 'nav__link is-active' : 'nav__link'}
                onClick={(event) => onNavigate(event, link.href)}
              >
                {link.label}
              </a>
            ))}
        </nav>

        {user && (
          <div className="account">
            <span className="account__name">{user.displayName}</span>
            <span className="account__email">{user.email}</span>
            <button type="button" className="button button--ghost" onClick={() => void signOut()}>
              Sign out
            </button>
          </div>
        )}
      </header>

      <main className="page">{children}</main>
    </div>
  )
}
