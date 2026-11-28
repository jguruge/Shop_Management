import { useState } from 'react'
import { Button, Checkbox, InlineNotification, Modal, PasswordInput, Select, SelectItem, Stack, Tag, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { errorMessage } from '../../lib/api'
import { formatDateTime, roleLabel } from '../../lib/format'
import { adminApi, type UserItem } from './api'

interface Form { username: string; fullName: string; email: string; mobile: string; role: string; password: string; isActive: boolean }

export default function UsersPage() {
  const queryClient = useQueryClient()
  const users = useQuery({ queryKey: ['users'], queryFn: adminApi.users })
  const [edit, setEdit] = useState<{ user: UserItem | null; form: Form } | null>(null)
  const [reset, setReset] = useState<{ user: UserItem; password: string } | null>(null)
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['users'] })
  const remove = useConfirmDelete<UserItem>({ what: 'user', name: (u) => `${u.fullName} (${u.username})`, remove: (u) => adminApi.deleteUser(u.id), invalidate: ['users'],
    note: 'Users who have made sales or used the cash drawer can’t be deleted — untick “Active” in Edit instead, so their history keeps their name.' })
  const save = useMutation({
    mutationFn: () => {
      const f = edit!.form
      return edit!.user
        ? adminApi.updateUser(edit!.user.id, { fullName: f.fullName, email: f.email, mobile: f.mobile || null, role: f.role, isActive: f.isActive })
        : adminApi.createUser({ username: f.username, fullName: f.fullName, email: f.email, mobile: f.mobile || undefined, role: f.role, password: f.password })
    },
    onSuccess: () => { setEdit(null); refresh() },
  })
  const doReset = useMutation({ mutationFn: () => adminApi.resetPassword(reset!.user.id, reset!.password), onSuccess: () => { setReset(null); refresh() } })
  const f = edit?.form
  const set = (patch: Partial<Form>) => setEdit((e) => e && { ...e, form: { ...e.form, ...patch } })

  return (
    <>
      <PageHeader title="Users" description="Admin: full access · Manager: stock, purchases, credit · Seller: sales and customers"
        actions={<Button renderIcon={Add} onClick={() => setEdit({ user: null, form: { username: '', fullName: '', email: '', mobile: '', role: 'Cashier', password: '', isActive: true } })}>Add user</Button>} />
      <SimpleTable rows={users.data} loading={users.isLoading} rowKey={(u) => u.id}
        columns={[
          { key: 'n', header: 'Name', render: (u) => <><strong>{u.fullName}</strong><div className="cell-sub">{u.username} · {u.email}</div></> },
          { key: 'r', header: 'Role', render: (u) => <Tag type={u.role === 'Admin' ? 'red' : u.role === 'Manager' ? 'purple' : 'blue'}>{roleLabel(u.role)}</Tag> },
          { key: 's', header: 'Status', render: (u) => <>{u.isActive ? 'Active' : 'Inactive'}{u.isLocked && <Tag size="sm" type="red">Locked</Tag>}</> },
          { key: 'l', header: 'Last login', render: (u) => formatDateTime(u.lastLoginAt) },
          { key: 'x', header: '', render: (u) => <div className="row-actions">
            <Button kind="ghost" size="sm" onClick={() => setEdit({ user: u, form: { username: u.username, fullName: u.fullName, email: u.email, mobile: u.mobile ?? '', role: u.role, password: '', isActive: u.isActive } })}>Edit</Button>
            <Button kind="ghost" size="sm" onClick={() => setReset({ user: u, password: '' })}>Reset password</Button>
            <Button kind="danger--ghost" size="sm" onClick={() => remove.ask(u)}>Delete</Button>
          </div> },
        ]} />
      {remove.modal}
      <Modal open={!!edit} modalHeading={edit?.user ? `Edit ${edit.user.username}` : 'Add user'} primaryButtonText={edit?.user ? 'Update' : 'Save'} secondaryButtonText="Cancel"
        primaryButtonDisabled={save.isPending} onRequestClose={() => setEdit(null)} onRequestSubmit={() => save.mutate()}>
        {f && <Stack gap={5}>
          {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
          {!edit?.user && <TextInput id="un" labelText="Username" value={f.username} onChange={(e) => set({ username: e.target.value })} />}
          <TextInput id="fn" labelText="Full name" value={f.fullName} onChange={(e) => set({ fullName: e.target.value })} />
          <TextInput id="em" labelText="Email" value={f.email} onChange={(e) => set({ email: e.target.value })} />
          <TextInput id="mo" labelText="Mobile" value={f.mobile} onChange={(e) => set({ mobile: e.target.value })} />
          <Select id="ro" labelText="Role" value={f.role} onChange={(e) => set({ role: e.target.value })}>
            <SelectItem value="Cashier" text="Seller" /><SelectItem value="Manager" text="Manager" /><SelectItem value="Admin" text="Admin" />
          </Select>
          {!edit?.user && <PasswordInput id="pw" labelText="Temporary password" helperText="They must change it at first login" value={f.password} onChange={(e) => set({ password: e.target.value })} />}
          {edit?.user && <Checkbox id="ac" labelText="Active" checked={f.isActive} onChange={(_e, { checked }) => set({ isActive: checked })} />}
        </Stack>}
      </Modal>
      <Modal open={!!reset} modalHeading={`Reset password — ${reset?.user.username}`} primaryButtonText="Reset" secondaryButtonText="Cancel"
        onRequestClose={() => setReset(null)} onRequestSubmit={() => doReset.mutate()}>
        <Stack gap={5}>
          {doReset.error && <InlineNotification kind="error" title={errorMessage(doReset.error)} lowContrast hideCloseButton />}
          <PasswordInput id="np" labelText="New temporary password" value={reset?.password ?? ''} onChange={(e) => setReset((r) => r && { ...r, password: e.target.value })} />
          <p className="form-hint">The user must change it at next login. Their other sessions are signed out.</p>
        </Stack>
      </Modal>
    </>
  )
}
