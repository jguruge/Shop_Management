import { useState, type FormEvent } from 'react'
import { Button, Form, InlineLoading, InlineNotification, PasswordInput, Stack, TextInput } from '@carbon/react'
import { ArrowRight } from '@carbon/icons-react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { errorMessage } from '../lib/api'
import { useAuth } from './context'
import './auth.scss'

export default function LoginPage() {
  const { user, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: { pathname: string; search?: string } } | null)?.from
  const target = from ? from.pathname + (from.search ?? '') : '/'

  const [usernameOrEmail, setUsernameOrEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  if (user) return <Navigate to={target} replace />

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    setSubmitting(true)
    try {
      const u = await login(usernameOrEmail, password)
      navigate(u.mustChangePassword ? '/change-password' : target, { replace: true })
    } catch (err) {
      setError(errorMessage(err))
      setSubmitting(false)
    }
  }

  return (
    <div className="auth-page">
      <div className="auth-panel">
        <Form onSubmit={submit} aria-label="Log in">
          <Stack gap={7}>
            <div>
              <h1 className="auth-title">Log in</h1>
              <p className="auth-subtitle">Shop Management — spare parts &amp; Caltex lubricants</p>
            </div>
            {error && <InlineNotification kind="error" title="Login failed" subtitle={error} lowContrast onClose={() => setError(null)} />}
            <TextInput id="usernameOrEmail" labelText="Username or email" autoComplete="username" value={usernameOrEmail}
              onChange={(e) => setUsernameOrEmail(e.target.value)} required autoFocus />
            <PasswordInput id="password" labelText="Password" autoComplete="current-password" value={password}
              onChange={(e) => setPassword(e.target.value)} required />
            {submitting ? <InlineLoading description="Logging in..." /> : (
              <Button type="submit" renderIcon={ArrowRight} className="auth-button">Continue</Button>
            )}
          </Stack>
        </Form>
      </div>
    </div>
  )
}
