import { useState } from 'react'
import { Button, InlineNotification, PasswordInput, Stack, Tile } from '@carbon/react'
import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { authApi } from '../../auth/api'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { errorMessage } from '../../lib/api'
import { roleLabel } from '../../lib/format'

export default function AccountPage() {
  const { user, isManager, refreshUser } = useAuth()
  const navigate = useNavigate()
  const [password, setPassword] = useState('')
  const [pin, setPin] = useState('')
  const savePin = useMutation({ mutationFn: () => authApi.setPin(password, pin), onSuccess: () => { setPassword(''); setPin(''); refreshUser() } })
  return (
    <>
      <PageHeader title="My account" description={`${user?.fullName} · ${user?.username} · ${roleLabel(user?.role ?? '')}`} />
      <Stack gap={6}>
        <div><Button kind="tertiary" onClick={() => navigate('/change-password')}>Change password</Button></div>
        {isManager && (
          <Tile className="narrow-tile">
            <Stack gap={5}>
              <h3>Approval PIN</h3>
              <p className="form-hint">Sellers ask for this PIN to sell below the minimum price, give a large discount, or go over a customer's credit limit.
                {user?.hasApprovalPin ? ' You have a PIN set.' : ' You have not set a PIN yet.'}</p>
              {savePin.error && <InlineNotification kind="error" title={errorMessage(savePin.error)} lowContrast hideCloseButton />}
              {savePin.isSuccess && <InlineNotification kind="success" title="PIN saved" lowContrast hideCloseButton />}
              <PasswordInput id="pw" labelText="Your password" value={password} onChange={(e) => setPassword(e.target.value)} />
              <PasswordInput id="pin" labelText="New PIN (4–6 digits)" inputMode="numeric" value={pin} onChange={(e) => setPin(e.target.value.replace(/\D/g, '').slice(0, 6))} />
              <Button disabled={!password || pin.length < 4 || savePin.isPending} onClick={() => savePin.mutate()}>Save PIN</Button>
            </Stack>
          </Tile>
        )}
      </Stack>
    </>
  )
}
