import { useState, type FormEvent } from 'react'
import { Button, Form, InlineNotification, PasswordInput, Stack } from '@carbon/react'
import { useNavigate } from 'react-router-dom'
import { errorMessage } from '../lib/api'
import { authApi } from './api'
import { useAuth } from './context'
import './auth.scss'

export default function ChangePasswordPage() {
  const { user, refreshUser, logout } = useAuth()
  const navigate = useNavigate()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [confirm, setConfirm] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (next !== confirm) return setError('The new passwords do not match.')
    setSaving(true)
    setError(null)
    try {
      await authApi.changePassword(current, next)
      await refreshUser()
      navigate('/', { replace: true })
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="auth-page">
      <div className="auth-panel">
        <Form onSubmit={submit}>
          <Stack gap={6}>
            <div>
              <h1 className="auth-title">Change password</h1>
              <p className="auth-subtitle">
                {user?.mustChangePassword ? 'Please choose a new password before continuing.' : 'Choose a new password.'}
              </p>
            </div>
            {error && <InlineNotification kind="error" title="Could not change password" subtitle={error} lowContrast hideCloseButton />}
            <PasswordInput id="current" labelText="Current password" value={current} onChange={(e) => setCurrent(e.target.value)} required />
            <PasswordInput id="new" labelText="New password" helperText="At least 8 characters with letters and numbers"
              value={next} onChange={(e) => setNext(e.target.value)} required />
            <PasswordInput id="confirm" labelText="Confirm new password" value={confirm} onChange={(e) => setConfirm(e.target.value)} required />
            <Button type="submit" disabled={saving} className="auth-button">{saving ? 'Saving…' : 'Change password'}</Button>
            <Button kind="ghost" onClick={logout}>Log out</Button>
          </Stack>
        </Form>
      </div>
    </div>
  )
}
