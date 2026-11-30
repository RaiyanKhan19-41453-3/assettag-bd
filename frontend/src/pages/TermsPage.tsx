import { useTranslation } from 'react-i18next'
import { LegalPageLayout } from '../components/layout/LegalPageLayout'

export function TermsPage() {
  const { t } = useTranslation()

  return (
    <LegalPageLayout
      title={t('legal.terms.title')}
      intro={t('legal.terms.intro')}
      backLabel={t('legal.backToLogin')}
      sections={[
        { title: t('legal.terms.accountsTitle'), body: t('legal.terms.accounts') },
        { title: t('legal.terms.dataTitle'), body: t('legal.terms.data') },
        { title: t('legal.terms.useTitle'), body: t('legal.terms.use') },
        { title: t('legal.terms.availabilityTitle'), body: t('legal.terms.availability') },
        { title: t('legal.terms.liabilityTitle'), body: t('legal.terms.liability') },
        { title: t('legal.terms.contactTitle'), body: t('legal.terms.contact') }
      ]}
    />
  )
}
