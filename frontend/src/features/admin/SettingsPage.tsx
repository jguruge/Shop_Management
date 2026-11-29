import { useEffect, useState } from 'react'
import { Button, Checkbox, Column, Grid, InlineNotification, NumberInput, Select, SelectItem, Tab, TabList, TabPanel, TabPanels, Tabs, TextArea, TextInput } from '@carbon/react'
import { Save } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { PageHeader } from '../../components/PageHeader'
import { PageLoading } from '../../components/States'
import { errorMessage } from '../../lib/api'
import { adminApi, type AppSettings } from './api'
import {
  getOilFilterCostPercent, getOilFilterMinimumPercent, saveOilFilterCostPercent, saveOilFilterMinimumPercent,
} from '../products/oilFilterPricing'

const days = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

export default function SettingsPage() {
  const queryClient = useQueryClient()
  const settings = useQuery({ queryKey: ['settings'], queryFn: adminApi.settings })
  const [s, setS] = useState<AppSettings | null>(null)
  const [oilFilterMinimumPercent, setOilFilterMinimumPercent] = useState(getOilFilterMinimumPercent)
  const [oilFilterCostPercent, setOilFilterCostPercent] = useState(getOilFilterCostPercent)
  const [oilFilterSettingsError, setOilFilterSettingsError] = useState<string | null>(null)
  useEffect(() => { if (settings.data) setS(settings.data) }, [settings.data])
  const save = useMutation({ mutationFn: () => adminApi.saveSettings(s!), onSuccess: (d) => queryClient.setQueryData(['settings'], d) })
  if (!s) return <PageLoading />

  const up = <G extends keyof AppSettings>(group: G, patch: Partial<AppSettings[G]>) => setS({ ...s, [group]: { ...s[group], ...patch } })
  const text = <G extends keyof AppSettings>(group: G, key: keyof AppSettings[G] & string, label: string, lg = 8) => (
    <Column sm={4} md={4} lg={lg}><TextInput id={`${group}-${key}`} labelText={label} value={String(s[group][key] ?? '')} onChange={(e) => up(group, { [key]: e.target.value } as Partial<AppSettings[G]>)} /></Column>
  )
  const num = <G extends keyof AppSettings>(group: G, key: keyof AppSettings[G] & string, label: string, helper?: string) => (
    <Column sm={4} md={4} lg={5}><NumberInput id={`${group}-${key}`} label={label} helperText={helper} hideSteppers min={0} value={Number(s[group][key])} onChange={(_e, { value }) => up(group, { [key]: Number(value) || 0 } as Partial<AppSettings[G]>)} /></Column>
  )
  const check = <G extends keyof AppSettings>(group: G, key: keyof AppSettings[G] & string, label: string) => (
    <Column sm={4} md={8} lg={16}><Checkbox id={`${group}-${key}`} labelText={label} checked={Boolean(s[group][key])} onChange={(_e, { checked }) => up(group, { [key]: checked } as Partial<AppSettings[G]>)} /></Column>
  )

  return (
    <>
      <PageHeader title="Settings" description="Secrets (API keys, SMS gateway, database) stay in backend/.env, not here."
        actions={<Button renderIcon={Save} disabled={save.isPending} onClick={() => save.mutate()}>Save settings</Button>} />
      {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast />}
      {save.isSuccess && <InlineNotification kind="success" title="Settings saved" lowContrast />}
      <Tabs>
        <TabList aria-label="Settings groups"><Tab>Shop</Tab><Tab>Sales & credit</Tab><Tab>Weekly alert</Tab><Tab>Stock & QR</Tab><Tab>Oil filters</Tab><Tab>Numbering & messages</Tab></TabList>
        <TabPanels>
          <TabPanel><Grid narrow>
            {text('shop', 'name', 'Shop name')}{text('shop', 'phone', 'Phone')}{text('shop', 'address', 'Address', 16)}
            {text('shop', 'email', 'Email')}{text('shop', 'vatNo', 'VAT / TIN')}{text('shop', 'receiptFooter', 'Receipt footer', 16)}
          </Grid></TabPanel>
          <TabPanel><Grid narrow>
            {num('sales', 'maxSellerDiscountPercent', 'Max discount % for sellers', 'Above this needs a manager PIN')}
            {num('sales', 'pettyCashLimit', 'Seller petty cash limit (LKR)')}
            {check('sales', 'allowNegativeStock', 'Allow selling more than the stock on hand')}
            {num('credit', 'defaultCreditPeriodDays', 'Default credit period (days)')}
            {num('credit', 'blockWhenOverdueDays', 'Block new credit when overdue more than (days)')}
            {check('credit', 'blockWhenOverLimit', 'Block credit above the customer credit limit (manager PIN overrides)')}
          </Grid></TabPanel>
          <TabPanel><Grid narrow>
            <Column sm={4} md={4} lg={5}>
              <Select id="wd" labelText="Day" value={s.weeklyAlert.day} onChange={(e) => up('weeklyAlert', { day: e.target.value })}>
                {days.map((d) => <SelectItem key={d} value={d} text={d} />)}
              </Select>
            </Column>
            {num('weeklyAlert', 'hour', 'Hour (0–23)')}{num('weeklyAlert', 'minute', 'Minute')}
            {num('weeklyAlert', 'includeNotDueOlderThanDays', 'Also include unpaid credit older than (days)', 'Even if not yet due')}
          </Grid></TabPanel>
          <TabPanel><Grid narrow>
            <Column sm={4} md={4} lg={8}>
              <Select id="cm" labelText="Cost price method" value={s.stock.costingMethod} onChange={(e) => up('stock', { costingMethod: e.target.value as 'LastCost' })}>
                <SelectItem value="LastCost" text="Last purchase cost" /><SelectItem value="WeightedAverage" text="Weighted average cost" />
              </Select>
            </Column>
            {text('qr', 'baseUrl', 'QR base URL (printed on labels)')}
            <Column sm={4} md={4} lg={8}>
              <Select id="ls" labelText="Default label size" value={s.qr.defaultLabelSize} onChange={(e) => up('qr', { defaultLabelSize: e.target.value })}>
                <SelectItem value="50x30" text="50 × 30 mm" /><SelectItem value="38x25" text="38 × 25 mm" /><SelectItem value="a4" text="A4 sheet" />
              </Select>
            </Column>
            {check('qr', 'showPriceOnLabel', 'Print selling price on labels')}
            {check('qr', 'publicPage', 'Public QR page (customers scanning with their phone see name, brand and price only)')}
          </Grid></TabPanel>
          <TabPanel><Grid narrow>
            <Column sm={4} md={4} lg={8}>
              <NumberInput id="oil-filter-minimum-percent" label="Minimum selling price (% of MRP)" min={0.01} max={100} step={0.01} hideSteppers
                helperText="Default: 89%. The MRP remains the maximum selling price."
                value={oilFilterMinimumPercent}
                onChange={(_e, { value }) => {
                  const percent = Number(value)
                  if (!Number.isFinite(percent) || percent <= 0 || percent > 100) return
                  try {
                    saveOilFilterMinimumPercent(percent)
                    setOilFilterMinimumPercent(percent)
                    setOilFilterSettingsError(null)
                  } catch (error) {
                    setOilFilterSettingsError(errorMessage(error))
                  }
                }} />
            </Column>
            <Column sm={4} md={4} lg={8}>
              <NumberInput id="oil-filter-cost-percent" label="Cost price (% of MRP)" min={0.01} max={100} step={0.01} hideSteppers
                helperText="Default: 75%. Cost is calculated automatically when entering MRP."
                value={oilFilterCostPercent}
                onChange={(_e, { value }) => {
                  const percent = Number(value)
                  if (!Number.isFinite(percent) || percent <= 0 || percent > 100) return
                  try {
                    saveOilFilterCostPercent(percent)
                    setOilFilterCostPercent(percent)
                    setOilFilterSettingsError(null)
                  } catch (error) {
                    setOilFilterSettingsError(errorMessage(error))
                  }
                }} />
            </Column>
            <Column sm={4} md={8} lg={16}>
              <p className="form-hint">Saved in this browser only. This setting is not written to the database or shared with other browsers.</p>
              {oilFilterSettingsError && <InlineNotification kind="error" title="Could not save oil-filter setting" subtitle={oilFilterSettingsError} lowContrast />}
            </Column>
          </Grid></TabPanel>
          <TabPanel><Grid narrow>
            {text('numbering', 'salePrefix', 'Sale prefix', 4)}{text('numbering', 'receiptPrefix', 'Receipt prefix', 4)}
            {text('numbering', 'returnPrefix', 'Return prefix', 4)}{text('numbering', 'customerPrefix', 'Customer prefix', 4)}
            <Column sm={4} md={8} lg={16}><TextArea id="te" labelText="Payment reminder (English)" helperText="{name} {shop} {balance} {date}" rows={3} value={s.templates.paymentReminderEn} onChange={(e) => up('templates', { paymentReminderEn: e.target.value })} /></Column>
            <Column sm={4} md={8} lg={16}><TextArea id="ts" labelText="Payment reminder (Sinhala)" rows={3} value={s.templates.paymentReminderSi} onChange={(e) => up('templates', { paymentReminderSi: e.target.value })} /></Column>
          </Grid></TabPanel>
        </TabPanels>
      </Tabs>
    </>
  )
}
