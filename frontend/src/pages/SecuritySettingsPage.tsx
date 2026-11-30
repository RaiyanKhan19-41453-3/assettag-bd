import { useState } from 'react'
import type { FormEvent } from 'react'
import { KeyRound, ShieldCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useAuth } from '../context/AuthContext'
import { useDisableTwoFactor, useEnrollTwoFactor, useVerifyTwoFactor } from '../hooks/useTwoFactor'
import type { TwoFactorEnrollResult } from '../types'

export function SecuritySettingsPage() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const enroll = useEnrollTwoFactor()
  const verify = useVerifyTwoFactor()
  const disable = useDisableTwoFactor()
  const [enrolled, setEnrolled] = useState<TwoFactorEnrollResult | null>(null)
  const [code, setCode] = useState('')
  const [enabled, setEnabled] = useState(Boolean(user?.twoFactorEnabled))

  const submitVerify = async (event: FormEvent) => {
    event.preventDefault()
    if (code.length < 6) return
    const result = await verify.mutateAsync({ code })
    setEnabled(Boolean(result.twoFactorEnabled))
    setEnrolled(null)
    setCode('')
  }

  const submitDisable = async (event: FormEvent) => {
    event.preventDefault()
    const result = await disable.mutateAsync({ code })
    setEnabled(Boolean(result.twoFactorEnabled))
    setCode('')
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.security.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.security.subtitle')}</p>
      </div>

      <div className="card p-5">
        <div className="flex flex-wrap items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-brand-50 dark:bg-brand-900/40 text-brand-600 dark:bg-brand-900/40 dark:text-brand-200">
            <ShieldCheck className="h-5 w-5" />
          </div>
          <div className="min-w-0 flex-1">
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">Two-factor authentication</h2>
            <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
              Current status: {enabled ? 'Enabled' : 'Not enabled'}
            </p>
          </div>
          {!enabled && (
            <button type="button" className="btn-primary" onClick={() => void enroll.mutateAsync().then(setEnrolled)} disabled={enroll.isPending}>
              <KeyRound className="h-4 w-4" /> Enroll
            </button>
          )}
        </div>

        {enrolled && (
          <div className="mt-5 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-900 p-4 dark:border-slate-700 dark:bg-slate-800">
            <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">Scan this secret with your authenticator app, then enter the 6-digit code.</p>
            {enrolled.qrCodeUri && <p className="mt-2 break-all font-mono text-xs text-brand-700 dark:text-brand-300">{enrolled.qrCodeUri}</p>}
            {enrolled.secret && (
              <p className="mt-2 font-mono text-sm font-bold tracking-wider text-slate-800 dark:text-slate-100">{enrolled.secret}</p>
            )}
            {enrolled.qrCodeBase64 && (
              <img src={`data:image/png;base64,${enrolled.qrCodeBase64}`} alt="Two-factor QR code" className="mt-3 h-40 w-40" />
            )}
            <form onSubmit={(event) => void submitVerify(event)} className="mt-4 flex flex-wrap gap-2">
              <input className="input-field max-w-40" inputMode="numeric" pattern="\d{6}" maxLength={6} placeholder="000000" value={code} onChange={(event) => setCode(event.target.value)} aria-label="Verification code" />
              <button type="submit" className="btn-primary" disabled={verify.isPending || code.length < 6}>Verify</button>
            </form>
          </div>
        )}

        {enabled && !enrolled && (
          <form onSubmit={(event) => void submitDisable(event)} className="mt-5 flex flex-wrap items-end gap-2 border-t border-slate-200 dark:border-slate-700 pt-5 dark:border-slate-700">
            <div>
              <label className="label-field" htmlFor="disable-code">Enter a code to disable 2FA</label>
              <input id="disable-code" className="input-field max-w-40" inputMode="numeric" pattern="\d{6}" maxLength={6} placeholder="000000" value={code} onChange={(event) => setCode(event.target.value)} />
            </div>
            <button type="submit" className="btn-danger" disabled={disable.isPending || code.length < 6}>Disable</button>
          </form>
        )}
      </div>
    </div>
  )
}
