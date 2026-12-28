import type { ReactNode } from 'react'
import { AuthProvider } from './auth/AuthProvider'
import { useAuth } from './auth/context'
import { Layout } from './components/Layout'
import { Redirect } from './components/Redirect'
import { DashboardPage } from './pages/DashboardPage'
import { AdminPage } from './pages/admin/AdminPage'
import { FormFillPage } from './pages/FormFillPage'
import { FormsPage } from './pages/FormsPage'
import { SignInPage } from './pages/SignInPage'
import { SubmissionDetailPage } from './pages/SubmissionDetailPage'
import { SubmissionsPage } from './pages/SubmissionsPage'
import { TeamPage } from './pages/TeamPage'
import { AppraisalDetailPage } from './pages/AppraisalDetailPage'
import { AppraisalsPage } from './pages/AppraisalsPage'
import { VerifyPage } from './pages/VerifyPage'
import { usePathname } from './router'
import './App.css'

const idPattern = /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/

function Routes() {
  const { state } = useAuth()
  const pathname = usePathname()

  if (state.status === 'loading') {
    return (
      <div className="auth">
        <section className="auth__card">
          <p className="muted" role="status">
            Restoring your session...
          </p>
        </section>
      </div>
    )
  }

  if (pathname === '/auth/verify') {
    return <VerifyPage />
  }

  if (state.status === 'signed-out') {
    return pathname === '/sign-in' ? <SignInPage /> : <Redirect to="/sign-in" />
  }

  if (pathname === '/' || pathname === '/sign-in') {
    return <Redirect to="/dashboard" />
  }

  const formMatch = pathname.match(/^\/forms\/([^/]+)$/)
  const submissionMatch = pathname.match(/^\/submissions\/([^/]+)$/)
  const appraisalMatch = pathname.match(/^\/appraisals\/([^/]+)$/)

  let page: ReactNode

  if (pathname === '/dashboard') {
    page = <DashboardPage />
  } else if (pathname === '/admin') {
    page = <AdminPage />
  } else if (pathname === '/forms') {
    page = <FormsPage />
  } else if (formMatch && idPattern.test(formMatch[1])) {
    page = <FormFillPage templateId={formMatch[1]} />
  } else if (pathname === '/submissions') {
    page = <SubmissionsPage />
  } else if (pathname === '/team') {
    page = <TeamPage />
  } else if (pathname === '/appraisals') {
    page = <AppraisalsPage />
  } else if (appraisalMatch && idPattern.test(appraisalMatch[1])) {
    page = <AppraisalDetailPage appraisalId={appraisalMatch[1]} />
  } else if (submissionMatch && idPattern.test(submissionMatch[1])) {
    page = <SubmissionDetailPage submissionId={submissionMatch[1]} />
  } else {
    page = (
      <section className="panel">
        <h1>Page not found</h1>
        <p className="muted">There is nothing at {pathname}.</p>
      </section>
    )
  }

  return <Layout>{page}</Layout>
}

function App() {
  return (
    <AuthProvider>
      <Routes />
    </AuthProvider>
  )
}

export default App
