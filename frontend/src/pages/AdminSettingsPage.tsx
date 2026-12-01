import { useEffect, useRef, useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import { ImagePlus, Palette, RotateCcw, Save, Settings, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import {
  DEFAULT_BRANDING,
  DEFAULT_PLAN,
  useTenantBranding,
  useTenantPlan,
  useUpdateTenantBranding,
  useUpdateTenantPlan
} from '../hooks/useAdminSettings'
import { useAssets } from '../hooks/useAssets'
import { useUsersCount } from '../hooks/useUsers'
import type { TenantBranding, TenantPlan } from '../types'

const HEX_COLOR = /^#[0-9a-fA-F]{6}$/

export function AdminSettingsPage() {
  const { t } = useTranslation()
  const { data: plan, isPlaceholderData: planPlaceholder } = useTenantPlan()
  const { data: branding, isPlaceholderData: brandingPlaceholder } = useTenantBranding()
  // The paged endpoint reports an exact total; /users is capped at 100 rows.
  const usersCount = useUsersCount(true)
  const { data: assets } = useAssets({ pageSize: 1 })
  const savePlan = useUpdateTenantPlan()
  const saveBranding = useUpdateTenantBranding()
  const logoInputRef = useRef<HTMLInputElement>(null)

  const [planForm, setPlanForm] = useState<TenantPlan>(plan ?? DEFAULT_PLAN)
  const [brandingForm, setBrandingForm] = useState<TenantBranding>(branding ?? DEFAULT_BRANDING)

  // The queries start with placeholder defaults. Never save those over the real
  // tenant settings: replace the form as soon as fetched data is available.
  useEffect(() => {
    if (!planPlaceholder && plan) setPlanForm(plan)
  }, [plan, planPlaceholder])

  useEffect(() => {
    if (!brandingPlaceholder && branding) setBrandingForm(branding)
  }, [branding, brandingPlaceholder])

  const handleLogo = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    if (!file) return
    const reader = new FileReader()
    reader.onload = () => setBrandingForm((current) => ({
      ...current,
      logoDataUrl: typeof reader.result === 'string' ? reader.result : current.logoDataUrl
    }))
    reader.readAsDataURL(file)
    event.target.value = ''
  }

  const submitPlan = async (event: FormEvent) => {
    event.preventDefault()
    try {
      const saved = await savePlan.mutateAsync({
        ...planForm,
        planName: planForm.planName.trim(),
        maxUsers: Number(planForm.maxUsers),
        maxAssets: Number(planForm.maxAssets),
        monthlyPriceBdt: Number(planForm.monthlyPriceBdt)
      })
      setPlanForm(saved)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const submitBranding = async (event: FormEvent) => {
    event.preventDefault()
    if (!HEX_COLOR.test(brandingForm.primaryColor)) return
    try {
      const saved = await saveBranding.mutateAsync({
        ...brandingForm,
        companyName: brandingForm.companyName.trim(),
        logoDataUrl: brandingForm.logoDataUrl || null,
        emailFooterHtml: brandingForm.emailFooterHtml || null
      })
      setBrandingForm(saved)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const color = HEX_COLOR.test(brandingForm.primaryColor) ? brandingForm.primaryColor : '#2563eb'

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.adminSettings.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.adminSettings.subtitle')}</p>
      </div>

      <section className="card p-5 sm:p-6">
        <div className="flex items-center gap-2">
          <Settings className="h-5 w-5 text-brand-600 dark:text-brand-300" />
          <h2 className="text-lg font-bold text-slate-900 dark:text-slate-100">{t('admin.planTitle')}</h2>
        </div>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('admin.planDescription')}</p>

        <div className="mt-4 grid gap-3 sm:grid-cols-2">
          <div className="rounded-lg border border-slate-200 p-3 dark:border-slate-700">
            <p className="text-xs font-medium text-slate-500 dark:text-slate-400">{t('admin.usersUsed')}</p>
            <p className="mt-1 text-lg font-bold text-slate-800 dark:text-slate-100">{usersCount} / {planForm.maxUsers}</p>
          </div>
          <div className="rounded-lg border border-slate-200 p-3 dark:border-slate-700">
            <p className="text-xs font-medium text-slate-500 dark:text-slate-400">{t('admin.assetsUsed')}</p>
            <p className="mt-1 text-lg font-bold text-slate-800 dark:text-slate-100">{assets?.totalCount ?? 0} / {planForm.maxAssets}</p>
          </div>
        </div>

        <form onSubmit={(event) => void submitPlan(event)} className="mt-5 space-y-4">
          <div>
            <label className="label-field" htmlFor="plan-name">{t('admin.planName')}</label>
            <input
              id="plan-name"
              className="input-field"
              value={planForm.planName}
              onChange={(event) => setPlanForm({ ...planForm, planName: event.target.value })}
              required
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <div>
              <label className="label-field" htmlFor="plan-users">{t('admin.maxUsers')}</label>
              <input
                id="plan-users"
                type="number"
                min={1}
                className="input-field"
                value={planForm.maxUsers}
                onChange={(event) => setPlanForm({ ...planForm, maxUsers: Number(event.target.value) })}
                required
              />
            </div>
            <div>
              <label className="label-field" htmlFor="plan-assets">{t('admin.maxAssets')}</label>
              <input
                id="plan-assets"
                type="number"
                min={1}
                className="input-field"
                value={planForm.maxAssets}
                onChange={(event) => setPlanForm({ ...planForm, maxAssets: Number(event.target.value) })}
                required
              />
            </div>
            <div>
              <label className="label-field" htmlFor="plan-price">{t('admin.monthlyPrice')}</label>
              <input
                id="plan-price"
                type="number"
                min={0}
                step="0.01"
                className="input-field"
                value={planForm.monthlyPriceBdt}
                onChange={(event) => setPlanForm({ ...planForm, monthlyPriceBdt: Number(event.target.value) })}
                required
              />
            </div>
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
              checked={planForm.isActive}
              onChange={(event) => setPlanForm({ ...planForm, isActive: event.target.checked })}
            />
            {t('privacy.active')}
          </label>
          <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setPlanForm(plan ?? DEFAULT_PLAN)} disabled={savePlan.isPending}>
              <RotateCcw className="h-4 w-4" /> {t('admin.reset')}
            </button>
            <button type="submit" className="btn-primary" disabled={savePlan.isPending}>
              <Save className="h-4 w-4" /> {savePlan.isPending ? t('privacy.saving') : t('admin.savePlan')}
            </button>
          </div>
        </form>
      </section>

      <section className="card p-5 sm:p-6">
        <div className="flex items-center gap-2">
          <Palette className="h-5 w-5 text-brand-600 dark:text-brand-300" />
          <h2 className="text-lg font-bold text-slate-900 dark:text-slate-100">{t('admin.brandingTitle')}</h2>
        </div>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('admin.brandingDescription')}</p>

        <form onSubmit={(event) => void submitBranding(event)} className="mt-5 space-y-4">
          <div>
            <label className="label-field" htmlFor="branding-company">{t('admin.companyName')}</label>
            <input
              id="branding-company"
              className="input-field"
              value={brandingForm.companyName}
              onChange={(event) => setBrandingForm({ ...brandingForm, companyName: event.target.value })}
              required
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <span className="label-field">{t('admin.logo')}</span>
              <input
                ref={logoInputRef}
                type="file"
                accept="image/*"
                className="hidden"
                onChange={handleLogo}
                aria-label={t('admin.chooseLogo')}
              />
              <div className="flex flex-wrap items-center gap-3">
                <button type="button" className="btn-secondary" onClick={() => logoInputRef.current?.click()}>
                  <ImagePlus className="h-4 w-4" /> {t('admin.chooseLogo')}
                </button>
                {brandingForm.logoDataUrl && (
                  <>
                    <img src={brandingForm.logoDataUrl} alt="Logo preview" className="h-14 w-14 rounded border border-slate-200 object-contain dark:border-slate-600" />
                    <button
                      type="button"
                      className="inline-flex items-center gap-1 text-sm font-medium text-red-600 hover:underline"
                      onClick={() => setBrandingForm({ ...brandingForm, logoDataUrl: null })}
                    >
                      <X className="h-4 w-4" /> {t('admin.removeLogo')}
                    </button>
                  </>
                )}
              </div>
              <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t('admin.logoHint')}</p>
              <input
                className="input-field mt-2 font-mono text-xs"
                value={brandingForm.logoDataUrl ?? ''}
                onChange={(event) => setBrandingForm({ ...brandingForm, logoDataUrl: event.target.value || null })}
                placeholder="data:image/png;base64,…"
                aria-label={t('admin.logoDataUrl')}
              />
            </div>
            <div>
              <label className="label-field" htmlFor="branding-color">{t('admin.primaryColor')}</label>
              <div className="flex items-center gap-2">
                <input
                  type="color"
                  className="h-10 w-12 cursor-pointer rounded border border-slate-300 dark:border-slate-600"
                  value={color}
                  onChange={(event) => setBrandingForm({ ...brandingForm, primaryColor: event.target.value })}
                  aria-label={t('admin.primaryColor')}
                />
                <input
                  id="branding-color"
                  className="input-field"
                  value={brandingForm.primaryColor}
                  onChange={(event) => setBrandingForm({ ...brandingForm, primaryColor: event.target.value })}
                  placeholder="#2563eb"
                  required
                />
              </div>
            </div>
          </div>
          <div>
            <label className="label-field" htmlFor="branding-footer">{t('admin.emailFooter')}</label>
            <textarea
              id="branding-footer"
              className="input-field min-h-24 font-mono text-xs"
              value={brandingForm.emailFooterHtml ?? ''}
              onChange={(event) => setBrandingForm({ ...brandingForm, emailFooterHtml: event.target.value })}
              placeholder="&lt;p&gt;…&lt;/p&gt;"
            />
            <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t('admin.emailFooterHint')}</p>
          </div>
          <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setBrandingForm(branding ?? DEFAULT_BRANDING)} disabled={saveBranding.isPending}>
              <RotateCcw className="h-4 w-4" /> {t('admin.reset')}
            </button>
            <button type="submit" className="btn-primary" disabled={saveBranding.isPending || !HEX_COLOR.test(brandingForm.primaryColor)}>
              <Save className="h-4 w-4" /> {saveBranding.isPending ? t('privacy.saving') : t('admin.saveBranding')}
            </button>
          </div>
        </form>
      </section>
    </div>
  )
}
